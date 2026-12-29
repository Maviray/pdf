using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// Puts a TIFF page's pixels together from its strips or tiles (specs TF-02, TF-03), as <see cref="SampleLayout"/> has them: a
/// pixel's colours beside one another, 16 bits with the high byte first, 0 as black, and the alpha apart from them and not
/// multiplied into them. The rows go through one small buffer, so that nothing else is held, but for a byte a pixel while the
/// colours that a multiplied alpha has lost are filled in.
/// </summary>
/// <param name="page">The page.</param>
/// <param name="segments">The bytes of its strips or tiles, as they are stored.</param>
internal sealed class TiffPixels(TiffPage page, ReadOnlyMemory<byte>[] segments)
{
    // How much is decoded at once, where that is several rows. A call for each row of a few bytes would take longer than the
    // decoding.
    private const int BufferLength = 65_536;

    // The samples of a pixel that one strip or tile holds.
    private readonly int _channels = page.InPlanes ? 1 : page.Channels;

    private readonly int _top = (1 << page.Bits) - 1;

    // Takes a row of a strip or tile, its samples as they are in the page: the first channel it holds, and its place.
    private delegate void RowTaker(ReadOnlySpan<byte> row, int plane, int left, int y);

    /// <summary>Whether no pixel is transparent. It decodes the page whole, and keeps nothing of it.</summary>
    /// <exception cref="NotSupportedException">The data is of a kind that the library doesn't read.</exception>
    /// <exception cref="InvalidDataException">The data is damaged.</exception>
    public bool IsOpaque()
    {
        var isOpaque = true;
        ReadRows(_ => true, (row, plane, left, _) =>
        {
            if (!isOpaque || !HoldsAlpha(plane))
            {
                return;
            }

            var count = Visible(left);
            for (var x = 0; x < count && isOpaque; x++)
            {
                isOpaque = Sample(row, AlphaIn(x)) == _top;
            }
        });
        return isOpaque;
    }

    /// <summary>The page's colours, and its alphas where <paramref name="layout"/> has a mask.</summary>
    public (byte[] Colour, byte[]? Mask) Decode(SampleLayout layout)
    {
        var (rowBytes, maskBytes) = ((int)layout.RowBytes, layout.MaskBits / 8 * page.Width);
        var colour = new byte[rowBytes * page.Height];
        var mask = maskBytes == 0 ? null : new byte[maskBytes * page.Height];
        ReadRows(plane => HoldsColours(plane) || (mask is not null && HoldsAlpha(plane)), (row, plane, left, y) =>
        {
            if (HoldsColours(plane))
            {
                CopyColours(row, plane, left, colour.AsSpan(y * rowBytes, rowBytes));
            }

            if (mask is not null && HoldsAlpha(plane))
            {
                CopyAlphas(row, left, mask.AsSpan(y * maskBytes, maskBytes));
            }
        });

        for (var y = 0; y < page.Height; y++)
        {
            var row = colour.AsSpan(y * rowBytes, rowBytes);
            if (mask is not null && page.IsAssociated)
            {
                DivideOut(row, mask.AsSpan(y * maskBytes, maskBytes));
            }

            if (page.Colours == TiffColours.WhiteIsZero)
            {
                TurnRound(row);
            }
        }

        // Multiplied by an alpha of 0, a colour is lost. Black in its place would darken the edge of what is visible, as viewers
        // scale the colours apart from the mask.
        if (mask is not null && page.IsAssociated)
        {
            HiddenColours.Spread(mask, layout.MaskBits / 8, page.Width, (from, to) => CopyPixel(colour, rowBytes, from, to));
        }

        return (colour, mask);
    }

    private bool HoldsColours(int plane) => plane < page.ColourChannels;

    private bool HoldsAlpha(int plane) => page.AlphaChannel >= 0 && (!page.InPlanes || plane == page.AlphaChannel);

    // The pixels of a strip or tile that are part of the page.
    private int Visible(int left) => Math.Min(page.SegmentWidth, page.Width - left);

    // The number of a pixel's alpha among its strip's or tile's samples.
    private long AlphaIn(int x) => ((long)x * _channels) + (page.InPlanes ? 0 : page.AlphaChannel);

    // Decodes the strips or tiles of each plane that is wanted, and gives their rows that are part of the page.
    private void ReadRows(Func<int, bool> wants, RowTaker take)
    {
        var rowBytes = page.SegmentRowBytes;
        var most = Math.Clamp(BufferLength / rowBytes, 1, page.SegmentHeight);
        var buffer = new byte[rowBytes * most];
        var perPlane = page.SegmentsAcross * page.SegmentsDown;
        using var data = TiffData.For(page.Compression, page.SegmentName);
        for (var i = 0; i < segments.Length; i++)
        {
            var plane = i / perPlane;
            if (!wants(plane))
            {
                continue;
            }

            var left = i % page.SegmentsAcross * page.SegmentWidth;
            var top = i % perPlane / page.SegmentsAcross * page.SegmentHeight;
            var bottom = Math.Min((long)top + page.SegmentHeight, page.Height);
            data.Start(segments[i], i);
            for (var y = top; y < bottom;)
            {
                var rows = buffer.AsSpan(0, rowBytes * (int)Math.Min(most, bottom - y));
                data.Read(rows);
                for (; !rows.IsEmpty; rows = rows[rowBytes..])
                {
                    var row = rows[..rowBytes];
                    Restore(row);
                    take(row, plane, left, y++);
                }
            }

            data.End();
        }
    }

    // Puts the high byte of a sample of 16 bits first, and adds up the differences of the predictor (TIFF 6.0, section 14).
    private void Restore(Span<byte> row)
    {
        if (page.Bits == 16 && !page.BigEndian)
        {
            var samples = MemoryMarshal.Cast<byte, ushort>(row);
            BinaryPrimitives.ReverseEndianness(samples, samples);
        }

        if (!page.HasPredictor)
        {
            return;
        }

        if (page.Bits == 8)
        {
            for (var i = _channels; i < row.Length; i++)
            {
                row[i] += row[i - _channels];
            }

            return;
        }

        for (var i = 2 * _channels; i < row.Length; i += 2)
        {
            var before = BinaryPrimitives.ReadUInt16BigEndian(row[(i - (2 * _channels))..]);
            BinaryPrimitives.WriteUInt16BigEndian(row[i..], (ushort)(BinaryPrimitives.ReadUInt16BigEndian(row[i..]) + before));
        }
    }

    // Copies the colours of a strip's or tile's row to their places in the page's.
    private void CopyColours(ReadOnlySpan<byte> row, int plane, int left, Span<byte> colours)
    {
        var count = Visible(left);
        if (_channels == page.ColourChannels)
        {
            var pixelBits = (long)_channels * page.Bits;
            CopyBits(row, colours, left * pixelBits, count * pixelBits);
        }
        else if (page.Bits < 8)
        {
            for (var x = 0; x < count; x++)
            {
                SetSample(colours, left + (long)x, Sample(row, (long)x * _channels));
            }
        }
        else
        {
            var size = page.Bits / 8;
            var length = (page.InPlanes ? 1 : page.ColourChannels) * size;
            var (step, pixel) = (_channels * size, page.ColourChannels * size);
            colours = colours[((left * pixel) + (plane * size))..];
            for (var x = 0; x < count; x++)
            {
                row.Slice(x * step, length).CopyTo(colours[(x * pixel)..]);
            }
        }
    }

    // Copies the first bits of a row to a place in another, whose bits from there on are still 0. A tile can start inside a byte.
    private static void CopyBits(ReadOnlySpan<byte> from, Span<byte> to, long at, long length)
    {
        var bytes = (int)((length + 7) / 8);
        var last = (byte)(from[bytes - 1] & (0xFF << (int)((8L * bytes) - length)));
        to = to[(int)(at / 8)..];
        var shift = (int)(at % 8);
        if (shift == 0)
        {
            from[..(bytes - 1)].CopyTo(to);
            to[bytes - 1] = last;
            return;
        }

        for (var i = 0; i < bytes; i++)
        {
            var value = i == bytes - 1 ? last : from[i];
            to[i] |= (byte)(value >> shift);
            if (i + 1 < to.Length)
            {
                to[i + 1] |= (byte)(value << (8 - shift));
            }
        }
    }

    // Copies the alphas of a strip's or tile's row: 16 bits as they are, and fewer widened to 8.
    private void CopyAlphas(ReadOnlySpan<byte> row, int left, Span<byte> alphas)
    {
        var count = Visible(left);
        for (var x = 0; x < count; x++)
        {
            var alpha = Sample(row, AlphaIn(x));
            if (page.Bits == 16)
            {
                BinaryPrimitives.WriteUInt16BigEndian(alphas[(2 * (left + x))..], (ushort)alpha);
            }
            else
            {
                alphas[left + x] = (byte)(alpha * byte.MaxValue / _top);
            }
        }
    }

    // Divides a row's colours by the alphas that are multiplied into them, to the nearest.
    private void DivideOut(Span<byte> colours, ReadOnlySpan<byte> alphas)
    {
        for (var x = 0; x < page.Width; x++)
        {
            var alpha = page.Bits == 16 ? BinaryPrimitives.ReadUInt16BigEndian(alphas[(2 * x)..]) : alphas[x] * _top / byte.MaxValue;
            if (alpha == _top)
            {
                continue;
            }

            for (var channel = 0; channel < page.ColourChannels; channel++)
            {
                var sample = ((long)x * page.ColourChannels) + channel;
                var colour = alpha == 0 ? 0 : (((uint)Sample(colours, sample) * (uint)_top) + ((uint)alpha / 2)) / (uint)alpha;
                SetSample(colours, sample, (int)Math.Min(colour, (uint)_top));
            }
        }
    }

    // Gives a pixel the colour of another. From 8 bits on, one pixel follows another without a gap at a row's end.
    private void CopyPixel(byte[] colours, int rowBytes, int from, int to)
    {
        if (page.Bits >= 8)
        {
            var size = page.ColourChannels * page.Bits / 8;
            colours.AsSpan(from * size, size).CopyTo(colours.AsSpan(to * size));
            return;
        }

        var row = colours.AsSpan(to / page.Width * rowBytes, rowBytes);
        SetSample(row, to % page.Width, Sample(colours.AsSpan(from / page.Width * rowBytes, rowBytes), from % page.Width));
    }

    // White as 0 to black as 0. The bits after the last pixel stay 0.
    private void TurnRound(Span<byte> row)
    {
        for (var i = 0; i < row.Length; i++)
        {
            row[i] = (byte)~row[i];
        }

        row[^1] &= (byte)(0xFF << (int)((8L * row.Length) - ((long)page.Width * page.Bits)));
    }

    // A sample of a row, the first in a byte's high bits, or its high byte first.
    private int Sample(ReadOnlySpan<byte> row, long index)
    {
        var bits = page.Bits;
        if (bits == 16)
        {
            return BinaryPrimitives.ReadUInt16BigEndian(row[(int)(2 * index)..]);
        }

        var bit = index * bits;
        return (row[(int)(bit / 8)] >> (8 - bits - (int)(bit % 8))) & _top;
    }

    private void SetSample(Span<byte> row, long index, int value)
    {
        var bits = page.Bits;
        if (bits == 16)
        {
            BinaryPrimitives.WriteUInt16BigEndian(row[(int)(2 * index)..], (ushort)value);
            return;
        }

        var (at, shift) = ((int)(index * bits / 8), 8 - bits - (int)(index * bits % 8));
        row[at] = (byte)((row[at] & ~(_top << shift)) | (value << shift));
    }
}
