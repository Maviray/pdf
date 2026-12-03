using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// Builds PNG files from pixels: any colour type, bit depth and filter, interlaced or not (P2.12 plan, ruling 7). Its CRC
/// is its own bitwise loop, apart from the library's table. Without <see cref="Pixels"/>, every sample is 0, and the
/// rows are compressed one at a time, so that a very large image needs no pixel array.
/// </summary>
internal sealed class TestPngBuilder
{
    private static readonly int[] FirstRow = [0, 0, 4, 0, 2, 0, 1];
    private static readonly int[] FirstColumn = [0, 4, 0, 2, 0, 1, 0];
    private static readonly int[] RowStep = [8, 8, 8, 4, 4, 2, 2];
    private static readonly int[] ColumnStep = [8, 8, 4, 4, 2, 2, 1];

    private readonly int _width;
    private readonly int _height;
    private readonly int _colourType;
    private readonly int _bitDepth;
    private readonly bool _interlaced;
    private readonly List<(string Type, byte[] Data, bool RightCrc)> _extra = [];
    private ushort[]? _samples;
    private byte[]? _palette;
    private byte[]? _transparency;
    private byte[]? _physical;
    private byte[] _filters = [0];
    private int _idatChunks = 1;
    private int _rawTail;
    private bool _breakAdler;
    private byte[]? _imageData;

    public TestPngBuilder(int width, int height, int colourType, int bitDepth, bool interlaced = false)
    {
        _width = width;
        _height = height;
        _colourType = colourType;
        _bitDepth = bitDepth;
        _interlaced = interlaced;
    }

    public int Width => _width;

    public int Height => _height;

    public int ColourType => _colourType;

    /// <summary>Samples per pixel: 1, 3, 1, 2 or 4 for colour types 0, 2, 3, 4 and 6.</summary>
    public int Channels => _colourType switch { 2 => 3, 4 => 2, 6 => 4, _ => 1 };

    /// <summary>The samples, row-major, <see cref="Channels"/> per pixel, each at the bit depth.</summary>
    public ushort[]? Samples => _samples;

    public TestPngBuilder Pixels(ushort[] samples)
    {
        _samples = samples;
        return this;
    }

    public TestPngBuilder Palette(params (byte R, byte G, byte B)[] entries)
    {
        _palette = [.. entries.SelectMany(entry => new[] { entry.R, entry.G, entry.B })];
        return this;
    }

    /// <summary><c>tRNS</c>: a grey key (one value), an RGB key (three), or a palette's alphas (one byte each).</summary>
    public TestPngBuilder Transparency(params ushort[] values)
    {
        _transparency = _colourType == 3
            ? [.. values.Select(value => (byte)value)]
            : [.. values.SelectMany(value => new[] { (byte)(value >> 8), (byte)value })];
        return this;
    }

    public TestPngBuilder Physical(uint x, uint y, byte unit)
    {
        _physical = new byte[9];
        BinaryPrimitives.WriteUInt32BigEndian(_physical, x);
        BinaryPrimitives.WriteUInt32BigEndian(_physical.AsSpan(4), y);
        _physical[8] = unit;
        return this;
    }

    /// <summary>The filter types of the rows, in turn, repeating.</summary>
    public TestPngBuilder Filters(params byte[] perRow)
    {
        _filters = perRow;
        return this;
    }

    /// <summary>Splits the zlib stream into <paramref name="count"/> <c>IDAT</c>s, with an empty one second.</summary>
    public TestPngBuilder IdatChunks(int count)
    {
        _idatChunks = count;
        return this;
    }

    /// <summary>A chunk before the image data.</summary>
    public TestPngBuilder Chunk(string type, byte[] data, bool rightCrc = true)
    {
        _extra.Add((type, data, rightCrc));
        return this;
    }

    /// <summary>Adds <paramref name="delta"/> bytes to the uncompressed data, or removes them if negative.</summary>
    public TestPngBuilder RawTail(int delta)
    {
        _rawTail = delta;
        return this;
    }

    /// <summary>Breaks the zlib stream's Adler-32.</summary>
    public TestPngBuilder BreakAdler()
    {
        _breakAdler = true;
        return this;
    }

    /// <summary>The <c>IDAT</c> data, as given instead of compressed from the rows.</summary>
    public TestPngBuilder ImageData(byte[] data)
    {
        _imageData = data;
        return this;
    }

    public byte[] Build()
    {
        var chunks = new List<byte[]> { ChunkBytes("IHDR", Header()) };
        if (_palette is not null)
        {
            chunks.Add(ChunkBytes("PLTE", _palette));
        }

        if (_transparency is not null)
        {
            chunks.Add(ChunkBytes("tRNS", _transparency));
        }

        if (_physical is not null)
        {
            chunks.Add(ChunkBytes("pHYs", _physical));
        }

        chunks.AddRange(_extra.Select(chunk => ChunkBytes(chunk.Type, chunk.Data, chunk.RightCrc)));
        chunks.AddRange(ImageDataChunks());
        chunks.Add(ChunkBytes("IEND", []));
        return Png([.. chunks]);
    }

    /// <summary>The <c>IHDR</c> data, with a given compression, filter and interlace method if set.</summary>
    public byte[] Header(byte compression = 0, byte filter = 0, byte? interlace = null)
    {
        var header = new byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(header, (uint)_width);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4), (uint)_height);
        header[8] = (byte)_bitDepth;
        header[9] = (byte)_colourType;
        header[10] = compression;
        header[11] = filter;
        header[12] = interlace ?? (byte)(_interlaced ? 1 : 0);
        return header;
    }

    /// <summary>The <c>IDAT</c> chunks: the zlib stream of the rows, split as <see cref="IdatChunks"/> says.</summary>
    public IEnumerable<byte[]> ImageDataChunks()
    {
        var zlib = _imageData ?? Compressed();
        if (_idatChunks <= 1)
        {
            return [ChunkBytes("IDAT", zlib)];
        }

        var parts = new List<byte[]>();
        var size = (zlib.Length + _idatChunks - 2) / (_idatChunks - 1);
        for (var start = 0; start < zlib.Length; start += size)
        {
            parts.Add(ChunkBytes("IDAT", zlib[start..Math.Min(zlib.Length, start + size)]));
            if (parts.Count == 1)
            {
                parts.Add(ChunkBytes("IDAT", []));
            }
        }

        return parts;
    }

    /// <summary>The signature and the chunks.</summary>
    public static byte[] Png(params byte[][] chunks) => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, .. chunks.SelectMany(chunk => chunk)];

    /// <summary>A chunk: its length, type, data and CRC, or a CRC off by one.</summary>
    public static byte[] ChunkBytes(string type, byte[] data, bool rightCrc = true)
    {
        var chunk = new byte[12 + data.Length];
        BinaryPrimitives.WriteUInt32BigEndian(chunk, (uint)data.Length);
        Encoding.ASCII.GetBytes(type, chunk.AsSpan(4, 4));
        data.CopyTo(chunk, 8);
        var crc = Crc(chunk.AsSpan(4, 4 + data.Length)) + (rightCrc ? 0u : 1u);
        BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(8 + data.Length), crc);
        return chunk;
    }

    /// <summary>CRC-32 bit by bit, as the PNG specification's sample code computes it, without a table.</summary>
    public static uint Crc(ReadOnlySpan<byte> data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var value in data)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;
            }
        }

        return crc ^ 0xFFFFFFFFu;
    }

    /// <summary>Puts every chunk's CRC right, as far as the chunks' lengths let the walk go.</summary>
    public static byte[] WithRightCrcs(byte[] png)
    {
        var file = (byte[])png.Clone();
        var position = 8;
        while (position + 12 <= file.Length)
        {
            var length = BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(position));
            if (length > file.Length - position - 12)
            {
                break;
            }

            BinaryPrimitives.WriteUInt32BigEndian(file.AsSpan(position + 8 + (int)length), Crc(file.AsSpan(position + 4, 4 + (int)length)));
            position += 12 + (int)length;
        }

        return file;
    }

    private byte[] Compressed()
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.Fastest, leaveOpen: true))
        {
            if (_rawTail < 0)
            {
                // Only small images lose bytes, so their rows can be held whole.
                using var raw = new MemoryStream();
                WriteRows(raw);
                zlib.Write(raw.GetBuffer(), 0, (int)raw.Length + _rawTail);
            }
            else
            {
                WriteRows(zlib);
                for (var i = 0; i < _rawTail; i++)
                {
                    zlib.WriteByte(0);
                }
            }
        }

        var zlibBytes = output.ToArray();
        if (_breakAdler)
        {
            zlibBytes[^1] ^= 0xFF;
        }

        return zlibBytes;
    }

    private void WriteRows(Stream destination)
    {
        // Rows of zeros, filtered with None, are zeros throughout: written a block at a time, for very large images.
        if (_samples is null && _filters is [0] && !_interlaced)
        {
            var zeros = new byte[1 << 16];
            for (var left = _height * (1 + ((((long)_width * Channels * _bitDepth) + 7) / 8)); left > 0; left -= zeros.Length)
            {
                destination.Write(zeros, 0, (int)Math.Min(left, zeros.Length));
            }

            return;
        }

        var rowIndex = 0;
        foreach (var (passWidth, passHeight, pixel) in Passes())
        {
            var rowBytes = ((passWidth * Channels * _bitDepth) + 7) / 8;
            var previous = new byte[rowBytes];
            for (var row = 0; row < passHeight; row++)
            {
                var raw = new byte[rowBytes];
                if (_samples is not null)
                {
                    for (var column = 0; column < passWidth; column++)
                    {
                        var (x, y) = pixel(column, row);
                        for (var channel = 0; channel < Channels; channel++)
                        {
                            Put(raw, (column * Channels) + channel, _samples[(((y * _width) + x) * Channels) + channel]);
                        }
                    }
                }

                var filter = _filters[rowIndex++ % _filters.Length];
                destination.WriteByte(filter);
                destination.Write(Filtered(filter, raw, previous));
                previous = raw;
            }
        }
    }

    private IEnumerable<(int Width, int Height, Func<int, int, (int X, int Y)> Pixel)> Passes()
    {
        if (!_interlaced)
        {
            yield return (_width, _height, (column, row) => (column, row));
            yield break;
        }

        for (var pass = 0; pass < 7; pass++)
        {
            var width = Math.Max(0, (_width - FirstColumn[pass] + ColumnStep[pass] - 1) / ColumnStep[pass]);
            var height = Math.Max(0, (_height - FirstRow[pass] + RowStep[pass] - 1) / RowStep[pass]);
            if (width > 0 && height > 0)
            {
                var p = pass;
                yield return (width, height, (column, row) => (FirstColumn[p] + (column * ColumnStep[p]), FirstRow[p] + (row * RowStep[p])));
            }
        }
    }

    private void Put(byte[] raw, int sampleIndex, ushort value)
    {
        switch (_bitDepth)
        {
            case 16:
                raw[sampleIndex * 2] = (byte)(value >> 8);
                raw[(sampleIndex * 2) + 1] = (byte)value;
                break;
            case 8:
                raw[sampleIndex] = (byte)value;
                break;
            default:
                var bit = sampleIndex * _bitDepth;
                raw[bit / 8] |= (byte)(value << (8 - _bitDepth - (bit % 8)));
                break;
        }
    }

    private byte[] Filtered(byte filter, byte[] raw, byte[] previous)
    {
        var bpp = Math.Max(1, Channels * _bitDepth / 8);
        var line = new byte[raw.Length];
        for (var i = 0; i < raw.Length; i++)
        {
            int left = i >= bpp ? raw[i - bpp] : 0;
            int up = previous[i];
            int upLeft = i >= bpp ? previous[i - bpp] : 0;
            var predictor = filter switch
            {
                1 => left,
                2 => up,
                3 => (left + up) / 2,
                4 => Paeth(left, up, upLeft),
                _ => 0,
            };
            line[i] = (byte)(raw[i] - predictor);
        }

        return line;
    }

    private static int Paeth(int a, int b, int c)
    {
        var p = a + b - c;
        var pa = Math.Abs(p - a);
        var pb = Math.Abs(p - b);
        var pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }
}
