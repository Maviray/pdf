using System.IO.Compression;
using System.Runtime.InteropServices;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// Inflates a PNG's image data and unfilters its rows, pass by pass, keeping only a block of rows and the row before it
/// (P2.12 plan). The call's check and the decoder both read the rows through it. Rows are taken a block of about 64 KiB
/// at a time and unfiltered in one loop, so a row of one pixel costs a few operations, not calls (P2.12 review).
/// Inflating stops one byte past the last row: a byte there is damage, and its absence means the zlib stream ended,
/// with its Adler-32 checked (ruling 4). Rows the data can't hold are refused before anything is allocated for them
/// (#131).
/// </summary>
internal static class PngRows
{
    // Deflate inflates at most 1,032 bytes from each byte: 258 from a length code and a distance code of a bit each.
    private const long MostInflatedPerByte = 1_032;

    /// <exception cref="InvalidDataException">The data isn't zlib data, ends early, runs past the last row, or has a row
    /// with an unknown filter type.</exception>
    /// <param name="header">The image's header.</param>
    /// <param name="zlib">Its joined image data.</param>
    /// <param name="each">What to do with each row, or null to check the data only.</param>
    /// <param name="paletteEntries">For the call's check of a palette image, its palette's entries: each pixel's index is
    /// checked against them as its row is unfiltered. 0 checks no index.</param>
    /// <exception cref="InvalidDataException">The data isn't zlib data, ends early, runs past the last row, has a row with
    /// an unknown filter type, or has a palette index past the palette's end.</exception>
    public static void Read(PngHeader header, ReadOnlyMemory<byte> zlib, RowAction? each, int paletteEntries = 0)
    {
        // A palette with every entry its bit depth indexes can't be indexed past its end.
        var checksIndices = paletteEntries > 0 && paletteEntries < 1 << header.BitDepth;
        CheckZlibHeader(zlib.Span);
        var passes = header.Interlaced ? Adam7.Passes : 1;

        // Every row with its filter byte, and one byte more, is all that is ever inflated.
        var rows = 0L;
        for (var pass = 0; pass < passes; pass++)
        {
            var (width, height) = Size(header, pass);
            rows += width == 0 ? 0 : height * (1 + header.RowBytes(width));
        }

        // A few bytes of data can't fill a row of millions of pixels, so such rows are damage, found before a buffer is
        // allocated for them (#131).
        if (rows > MostInflatedPerByte * zlib.Length)
        {
            throw Damaged("its image data ends before its last row");
        }

        using var compressed = MemoryMarshal.TryGetArray(zlib, out var segment)
            ? new MemoryStream(segment.Array!, segment.Offset, segment.Count, writable: false)
            : new MemoryStream(zlib.ToArray(), writable: false);
        using var inflater = new ZLibStream(compressed, CompressionMode.Decompress);
        var inflated = new Inflated(inflater, rows + 1);
        var rowNumber = 0;
        for (var pass = 0; pass < passes; pass++)
        {
            var (width, height) = Size(header, pass);
            if (width == 0 || height == 0)
            {
                continue;
            }

            // A line is a row's filter byte and its bytes. A block holds whole lines, and the row above the block's first
            // is kept apart.
            var length = checked((int)header.RowBytes(width));
            var line = length + 1;
            var perBlock = Math.Max(1, (1 << 16) / line);
            var block = new byte[perBlock * line];
            var above = new byte[length];
            for (var first = 0; first < height; first += perBlock)
            {
                var count = Math.Min(perBlock, height - first);
                var lines = block.AsSpan(0, count * line);
                if (!inflated.Take(lines))
                {
                    throw Damaged("its image data ends before its last row");
                }

                for (var i = 0; i < count; i++)
                {
                    rowNumber++;
                    var filter = lines[i * line];
                    if (filter > 4)
                    {
                        throw Damaged($"its row {rowNumber} has filter type {filter}, and PNG's are 0 to 4");
                    }

                    var row = lines.Slice((i * line) + 1, length);
                    Unfilter(filter, row, i == 0 ? above : lines.Slice(((i - 1) * line) + 1, length), header.BytesPerPixel);
                    if (checksIndices)
                    {
                        CheckIndices(header.BitDepth, row, width, paletteEntries);
                    }

                    each?.Invoke(pass, first + i, row);
                }

                lines.Slice(((count - 1) * line) + 1, length).CopyTo(above);
            }
        }

        if (inflated.Take(new byte[1]))
        {
            throw Damaged("its image data runs past its last row");
        }
    }

    // Each of the row's pixels, unpacked from its bits; the padding bits after the last are ignored.
    private static void CheckIndices(int depth, ReadOnlySpan<byte> row, int width, int entries)
    {
        if (depth == 8)
        {
            var past = row[..width].IndexOfAnyInRange((byte)entries, byte.MaxValue);
            if (past >= 0)
            {
                throw PastPalette(row[past], entries);
            }

            return;
        }

        for (var i = 0; i < width; i++)
        {
            var bit = i * depth;
            var index = (row[bit / 8] >> (8 - depth - (bit % 8))) & ((1 << depth) - 1);
            if (index >= entries)
            {
                throw PastPalette(index, entries);
            }
        }
    }

    private static InvalidDataException PastPalette(int index, int entries) =>
        Damaged($"a pixel's palette index {index} is past its palette's last, {entries - 1}");

    private static (int Width, int Height) Size(PngHeader header, int pass) =>
        header.Interlaced ? Adam7.PassSize(pass, header.Width, header.Height) : (header.Width, header.Height);

    // RFC 1950: deflate (CM 8) with a window of at most 32 KiB (CINFO 7), a check that divides by 31, and no preset
    // dictionary, which the PNG specification forbids. zlib's own refusals of these aren't InvalidDataException.
    private static void CheckZlibHeader(ReadOnlySpan<byte> zlib)
    {
        if (!HasZlibHeader(zlib))
        {
            throw Damaged("its image data isn't zlib data");
        }
    }

    /// <summary>Whether <paramref name="zlib"/> starts with a zlib header that PNG allows (RFC 1950).</summary>
    internal static bool HasZlibHeader(ReadOnlySpan<byte> zlib) =>
        zlib.Length >= 2 && (zlib[0] & 0x0F) == 8 && zlib[0] >> 4 <= 7 && ((zlib[0] << 8) | zlib[1]) % 31 == 0 && (zlib[1] & 0x20) == 0;

    // PNG's five filters, a loop each, so the filter is chosen once a row, not once a byte.
    private static void Unfilter(byte filter, Span<byte> row, ReadOnlySpan<byte> above, int bytesPerPixel)
    {
        switch (filter)
        {
            case 1:
                for (var i = bytesPerPixel; i < row.Length; i++)
                {
                    row[i] += row[i - bytesPerPixel];
                }

                break;
            case 2:
                for (var i = 0; i < row.Length; i++)
                {
                    row[i] += above[i];
                }

                break;
            case 3:
                for (var i = 0; i < row.Length; i++)
                {
                    row[i] += (byte)(((i >= bytesPerPixel ? row[i - bytesPerPixel] : 0) + above[i]) / 2);
                }

                break;
            case 4:
                for (var i = 0; i < row.Length; i++)
                {
                    row[i] += (byte)(i >= bytesPerPixel ? Paeth(row[i - bytesPerPixel], above[i], above[i - bytesPerPixel]) : above[i]);
                }

                break;
        }
    }

    private static int Paeth(int a, int b, int c)
    {
        var p = a + b - c;
        var pa = Math.Abs(p - a);
        var pb = Math.Abs(p - b);
        var pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }

    private static InvalidDataException Damaged(string problem) => new($"The PNG is damaged: {problem}.");

    /// <summary>
    /// The inflated bytes, taken through a buffer of 64 KiB, so a row of one pixel costs a copy, not an inflate. It
    /// inflates no more than <c>limit</c> bytes in all. zlib's errors, any exception of the inflater over its memory
    /// stream, become the PNG's damage.
    /// </summary>
    private sealed class Inflated(ZLibStream inflater, long limit)
    {
        private readonly byte[] _buffer = new byte[1 << 16];
        private long _left = limit;
        private int _offset;
        private int _filled;

        /// <summary>Fills <paramref name="destination"/>, or returns false if the data ends first.</summary>
        public bool Take(Span<byte> destination)
        {
            var copied = 0;
            while (copied < destination.Length)
            {
                if (_offset == _filled)
                {
                    if (_left == 0)
                    {
                        return false;
                    }

                    _offset = 0;
                    _filled = Inflate(_buffer.AsSpan(0, (int)Math.Min(_buffer.Length, _left)));
                    _left -= _filled;
                    if (_filled == 0)
                    {
                        return false;
                    }
                }

                var count = Math.Min(destination.Length - copied, _filled - _offset);
                _buffer.AsSpan(_offset, count).CopyTo(destination[copied..]);
                _offset += count;
                copied += count;
            }

            return true;
        }

        private int Inflate(Span<byte> buffer)
        {
            try
            {
                var total = 0;
                while (total < buffer.Length)
                {
                    var read = inflater.Read(buffer[total..]);
                    if (read == 0)
                    {
                        break;
                    }

                    total += read;
                }

                return total;
            }
            catch (Exception error) when (error is InvalidDataException or IOException)
            {
                throw new InvalidDataException("The PNG is damaged: its image data isn't zlib data.", error);
            }
        }
    }
}
