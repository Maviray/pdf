using System.Buffers.Binary;
using System.Globalization;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// Decodes the JPEGs the library reads (spec JD-01), written from ITU-T T.81: baseline, extended and progressive frames,
/// Huffman-coded, with 8-bit samples. Damage isn't filled in or worked around: a JPEG decodes whole, or not at all, with
/// the reason.
/// </summary>
internal sealed class JpegDecoder
{
    // For each block, its samples; and for a progressive JPEG its coefficients of 2 bytes, and the mask of the nonzero ones.
    private const int BytesOfBlock = InverseDct.BlockSize;
    private const int BytesOfProgressiveBlock = BytesOfBlock + (2 * InverseDct.BlockSize) + 8;

    private const int Tables = 4;

    // A progressive scan's Al: T.81, Table B.3.
    private const int MostLowBits = 13;

    private readonly JpegImage _image;
    private readonly JpegColours _colours;
    private readonly long _beside;
    private readonly ushort[]?[] _quantizers = new ushort[Tables][];
    private readonly JpegHuffmanTable?[] _dcTables = new JpegHuffmanTable?[Tables];
    private readonly JpegHuffmanTable?[] _acTables = new JpegHuffmanTable?[Tables];
    private JpegComponent[] _components = [];
    private int _mcusWide;
    private int _mcusHigh;
    private int _interval;
    private bool _progressive;

    // The scans read so far, so also the number of the last one, from 1.
    private int _scans;

    private JpegDecoder(JpegImage image, JpegColours colours, long beside) => (_image, _colours, _beside) = (image, colours, beside);

    /// <summary>
    /// The samples of <paramref name="image"/>, or null and the <paramref name="problem"/> that keeps it from being decoded:
    /// a phrase about the JPEG, such as "scan 1 has a wrong Huffman code in MCU 3". Its scans and MCUs are numbered from 1.
    /// </summary>
    /// <param name="image">The JPEG.</param>
    /// <param name="problem">Why it can't be decoded, or null.</param>
    /// <param name="beside">The bytes that the caller holds beside the decoder's, which count towards the limit of DS-06.</param>
    /// <param name="colours">What its components hold, or null for what it says itself.</param>
    /// <exception cref="ArgumentNullException"><paramref name="image"/> is null.</exception>
    public static JpegSamples? Decode(JpegImage image, out string? problem, long beside = 0, JpegColours? colours = null)
    {
        ArgumentNullException.ThrowIfNull(image);
        try
        {
            problem = null;
            return new JpegDecoder(image, colours ?? image.Colours, beside).Decode();
        }
        catch (Exception error) when (error is InvalidDataException or NotSupportedException)
        {
            problem = error.Message;
            return null;
        }
    }

    /// <summary>
    /// The samples of <paramref name="image"/>, whose components hold <paramref name="colours"/>, whatever it says itself. The
    /// message of an exception is a phrase about the JPEG, as the other method gives it.
    /// </summary>
    /// <param name="image">The JPEG.</param>
    /// <param name="colours">What its components hold.</param>
    /// <exception cref="ArgumentNullException"><paramref name="image"/> is null.</exception>
    /// <exception cref="InvalidDataException">The JPEG is damaged.</exception>
    /// <exception cref="NotSupportedException">Decoding it would take more memory than the library allows.</exception>
    public static JpegSamples Decode(JpegImage image, JpegColours colours)
    {
        ArgumentNullException.ThrowIfNull(image);
        return new JpegDecoder(image, colours, 0).Decode();
    }

    // Walks the segments that JpegImage kept: whole, one after another, and EOI last.
    private JpegSamples Decode()
    {
        var data = _image.Data.Span;
        var position = 2;
        while (true)
        {
            position = NextMarker(data, position);
            var marker = data[position++];
            if (marker == 0xD9)
            {
                return Finish();
            }

            if (marker == 0x01)
            {
                continue;
            }

            var length = BinaryPrimitives.ReadUInt16BigEndian(data[position..]);
            var payload = data.Slice(position + 2, length - 2);
            position += length;
            switch (marker)
            {
                case 0xC0 or 0xC1 or 0xC2:
                    _progressive = marker == 0xC2;
                    ReadFrame(payload);
                    break;
                case 0xC4:
                    ReadHuffmanTables(payload);
                    break;
                case 0xDB:
                    ReadQuantizers(payload);
                    break;
                case 0xDD:
                    _interval = payload.Length == 2 ? BinaryPrimitives.ReadUInt16BigEndian(payload) : throw DamagedSegment("DRI");
                    break;
                case 0xDA:
                    position = ReadScan(data, position, payload);
                    break;
            }
        }
    }

    // The code of the next marker that isn't a scan's data: what a scan leaves unread before it is passed over.
    private static int NextMarker(ReadOnlySpan<byte> data, int position)
    {
        while (true)
        {
            while (data[position] != 0xFF)
            {
                position++;
            }

            while (data[position] == 0xFF)
            {
                position++;
            }

            if (data[position] is not (0x00 or (>= 0xD0 and <= 0xD7)))
            {
                return position;
            }
        }
    }

    // JpegImage has checked the header's length, its precision and the number of components.
    private void ReadFrame(ReadOnlySpan<byte> payload)
    {
        var (widest, highest) = (1, 1);
        for (var at = 6; at < payload.Length; at += 3)
        {
            var (id, horizontal, vertical) = (payload[at], payload[at + 1] >> 4, payload[at + 1] & 15);
            if (horizontal is < 1 or > 4 || vertical is < 1 or > 4)
            {
                throw new InvalidDataException($"component {id} has sampling factors of {horizontal} by {vertical}, and they go from 1 to 4");
            }

            (widest, highest) = (Math.Max(widest, horizontal), Math.Max(highest, vertical));
        }

        _components = new JpegComponent[payload[5]];
        var (blocks, ownBlocks) = (0L, 0L);
        for (var i = 0; i < _components.Length; i++)
        {
            var at = 6 + (3 * i);
            var (id, horizontal, vertical) = (payload[at], payload[at + 1] >> 4, payload[at + 1] & 15);
            if (widest % horizontal != 0 || highest % vertical != 0)
            {
                throw new InvalidDataException($"component {id}'s sampling factors, {horizontal} by {vertical}, don't divide the largest, {widest} by {highest}");
            }

            if (Array.Exists(_components[..i], component => component.Id == id))
            {
                throw new InvalidDataException($"two of its components have the id {id}");
            }

            var component = new JpegComponent(id, horizontal, vertical, payload[at + 2], _image.PixelWidth, _image.PixelHeight, widest, highest);
            _components[i] = component;
            blocks += (long)component.BlocksWide * component.BlocksHigh;
            ownBlocks += (long)component.OwnBlocksWide * component.OwnBlocksHigh;
        }

        CheckSize(blocks, ownBlocks);
        _mcusWide = _components[0].BlocksWide / _components[0].Horizontal;
        _mcusHigh = _components[0].BlocksHigh / _components[0].Vertical;
        foreach (var component in _components)
        {
            component.Allocate(_progressive);
        }
    }

    // Before anything is allocated: DS-06's limit, and whether the data can hold the blocks at all. Each block's DC value
    // takes at least 1 bit, so a small file can't ask for much memory with a large frame (P4.6 plan, rulings 3 and 4).
    private void CheckSize(long blocks, long ownBlocks)
    {
        var bytes = blocks * (_progressive ? BytesOfProgressiveBlock : BytesOfBlock);
        if (RasterImage.OverTheLimit(bytes + _beside) is { } problem)
        {
            throw new NotSupportedException(problem);
        }

        if (ownBlocks > _image.Data.Length * 8L)
        {
            throw new InvalidDataException(string.Create(CultureInfo.InvariantCulture, $"its data is too short for its {ownBlocks:N0} blocks"));
        }
    }

    // T.81, B.2.4.1: tables of 64 quantizers, of 8 or 16 bits.
    private void ReadQuantizers(ReadOnlySpan<byte> payload)
    {
        while (payload.Length > 0)
        {
            var (precision, table) = (payload[0] >> 4, payload[0] & 15);
            var length = InverseDct.BlockSize * (precision + 1);
            if (precision > 1 || table >= Tables || payload.Length < 1 + length)
            {
                throw DamagedSegment("DQT");
            }

            // A table of its own each time: a component keeps the one of its first scan.
            var quantizers = new ushort[InverseDct.BlockSize];
            for (var k = 0; k < quantizers.Length; k++)
            {
                quantizers[k] = precision == 0 ? payload[1 + k] : BinaryPrimitives.ReadUInt16BigEndian(payload[(1 + (2 * k))..]);
            }

            _quantizers[table] = quantizers;
            payload = payload[(1 + length)..];
        }
    }

    // T.81, B.2.4.2: tables of a class, DC or AC, the number of codes of each length, and their symbols.
    private void ReadHuffmanTables(ReadOnlySpan<byte> payload)
    {
        while (payload.Length > 0)
        {
            var (kind, table) = (payload[0] >> 4, payload[0] & 15);
            if (kind > 1 || table >= Tables || payload.Length < 17)
            {
                throw DamagedSegment("DHT");
            }

            var counts = payload.Slice(1, 16);
            var codes = 0;
            foreach (var count in counts)
            {
                codes += count;
            }

            if (codes > 256 || payload.Length < 17 + codes)
            {
                throw DamagedSegment("DHT");
            }

            (kind == 0 ? _dcTables : _acTables)[table] = JpegHuffmanTable.Create(counts, payload.Slice(17, codes))
                ?? throw new InvalidDataException($"a Huffman table before scan {_scans + 1} isn't a valid code");
            payload = payload[(17 + codes)..];
        }
    }

    // T.81, B.2.3.
    private int ReadScan(ReadOnlySpan<byte> data, int position, ReadOnlySpan<byte> header)
    {
        _scans++;
        var count = header.Length == 0 ? 0 : header[0];
        if (count is < 1 or > 4 || header.Length != 4 + (2 * count))
        {
            throw new InvalidDataException($"the header of scan {_scans} is damaged");
        }

        // What a sequential scan's band and approximation say isn't checked, as it always sends whole blocks.
        var (first, last, high, low) = _progressive ? (header[^3], header[^2], header[^1] >> 4, header[^1] & 15) : (0, 63, 0, 0);
        var scanned = new JpegComponent[count];
        for (var i = 0; i < count; i++)
        {
            var (id, tables) = (header[1 + (2 * i)], header[2 + (2 * i)]);
            var component = Array.Find(_components, component => component.Id == id);
            if (component is null || Array.IndexOf(scanned, component) >= 0)
            {
                throw new InvalidDataException($"the header of scan {_scans} is damaged");
            }

            if (_progressive)
            {
                CheckScript(component, count, first, last, high, low);
            }
            else if (component.Quantizers is not null)
            {
                throw new InvalidDataException($"scan {_scans} sends component {id} again");
            }

            // A refinement of DC values sends bare bits, and needs no table.
            component.Quantizers ??= Table(_quantizers, component.QuantizerTable);
            component.DcTable = first == 0 && high == 0 ? Table(_dcTables, tables >> 4) : null;
            component.AcTable = last > 0 ? Table(_acTables, tables & 15) : null;
            component.Low.AsSpan(first..(last + 1)).Fill(low);
            scanned[i] = component;
        }

        var scan = new JpegScan(_scans, scanned, _interval, _progressive, first, last, high, low);
        return new JpegScanDecoder(data, position, scan, _mcusWide, _mcusHigh).Decode();
    }

    // T.81, G.1.1.1: DC values are sent apart, and before the component's others, which are sent for it alone. A
    // coefficient's first scan leaves out its low bits, and each scan after it sends one of them.
    private void CheckScript(JpegComponent component, int count, int first, int last, int high, int low)
    {
        var band = first == 0
            ? last == 0
            : first <= last && last < InverseDct.BlockSize && count == 1 && component.Low[0] != JpegComponent.NeverSent;
        if (!band || low > MostLowBits || (high > 0 && low != high - 1)
            || component.Low.AsSpan(first..(last + 1)).ContainsAnyExcept(high > 0 ? high : JpegComponent.NeverSent))
        {
            throw new InvalidDataException($"scan {_scans} breaks the rules of progressive scans");
        }
    }

    private T Table<T>(T?[] tables, int number)
        where T : class =>
        (number < Tables ? tables[number] : null) ?? throw new InvalidDataException($"scan {_scans} needs a table that isn't defined");

    private JpegSamples Finish()
    {
        if (Array.Find(_components, component => component.Quantizers is null) is { } missing)
        {
            throw new InvalidDataException($"its scans never send component {missing.Id}");
        }

        if (_progressive)
        {
            foreach (var component in _components)
            {
                var unfinished = component.Low.AsSpan().IndexOfAnyExcept(0);
                if (unfinished >= 0)
                {
                    throw new InvalidDataException($"its scans never send all of component {component.Id}'s coefficient {unfinished}");
                }

                component.TransformAll();
            }
        }

        return new JpegSamples(_image.PixelWidth, _image.PixelHeight, _colours, [.. _components.Select(component => component.ToPlane())]);
    }

    private InvalidDataException DamagedSegment(string name) => new($"its {name} segment before scan {_scans + 1} is damaged");
}
