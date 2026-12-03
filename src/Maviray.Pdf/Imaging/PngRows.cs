using System.IO.Compression;
using System.Runtime.InteropServices;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// Inflates a PNG's image data and unfilters its rows, pass by pass, keeping only the row before (P2.12 plan). The call's
/// check and the decoder both read the rows through it. Inflating goes through a buffer, and stops one byte past the
/// last row: a byte there is damage, and its absence means the zlib stream ended, with its Adler-32 checked (ruling 4).
/// </summary>
internal static class PngRows
{
    /// <exception cref="InvalidDataException">The data isn't zlib data, ends early, runs past the last row, or has a row
    /// with an unknown filter type.</exception>
    public static void Read(PngHeader header, ReadOnlyMemory<byte> zlib, RowAction each)
    {
        ArgumentNullException.ThrowIfNull(each);
        CheckZlibHeader(zlib.Span);
        using var compressed = MemoryMarshal.TryGetArray(zlib, out var segment)
            ? new MemoryStream(segment.Array!, segment.Offset, segment.Count, writable: false)
            : new MemoryStream(zlib.ToArray(), writable: false);
        using var inflater = new ZLibStream(compressed, CompressionMode.Decompress);
        var passes = header.Interlaced ? Adam7.Passes : 1;

        // Every row with its filter byte, and one byte more, is all that is ever inflated.
        var rows = 0L;
        for (var pass = 0; pass < passes; pass++)
        {
            var (width, height) = Size(header, pass);
            rows += width == 0 ? 0 : height * (1 + header.RowBytes(width));
        }

        var inflated = new Inflated(inflater, rows + 1);
        var rowNumber = 0;
        for (var pass = 0; pass < passes; pass++)
        {
            var (width, height) = Size(header, pass);
            if (width == 0 || height == 0)
            {
                continue;
            }

            // A line is a row's filter byte and its bytes, read in one piece.
            var length = checked((int)header.RowBytes(width));
            var previous = new byte[length + 1];
            var current = new byte[length + 1];
            for (var row = 0; row < height; row++)
            {
                rowNumber++;
                if (!inflated.Take(current))
                {
                    throw Damaged("its image data ends before its last row");
                }

                if (current[0] > 4)
                {
                    throw Damaged($"its row {rowNumber} has filter type {current[0]}, and PNG's are 0 to 4");
                }

                Unfilter(current[0], current.AsSpan(1), previous.AsSpan(1), header.BytesPerPixel);
                each(pass, row, current.AsSpan(1));
                (previous, current) = (current, previous);
            }
        }

        if (inflated.Take(new byte[1]))
        {
            throw Damaged("its image data runs past its last row");
        }
    }

    private static (int Width, int Height) Size(PngHeader header, int pass) =>
        header.Interlaced ? Adam7.PassSize(pass, header.Width, header.Height) : (header.Width, header.Height);

    // RFC 1950: deflate (CM 8) with a window of at most 32 KiB (CINFO 7), a check that divides by 31, and no preset
    // dictionary, which the PNG specification forbids. zlib's own refusals of these aren't InvalidDataException.
    private static void CheckZlibHeader(ReadOnlySpan<byte> zlib)
    {
        if (zlib.Length < 2 || (zlib[0] & 0x0F) != 8 || zlib[0] >> 4 > 7 || ((zlib[0] << 8) | zlib[1]) % 31 != 0 || (zlib[1] & 0x20) != 0)
        {
            throw Damaged("its image data isn't zlib data");
        }
    }

    private static void Unfilter(byte filter, Span<byte> row, ReadOnlySpan<byte> previous, int bytesPerPixel)
    {
        for (var i = 0; i < row.Length; i++)
        {
            int left = i >= bytesPerPixel ? row[i - bytesPerPixel] : 0;
            int up = previous[i];
            int upLeft = i >= bytesPerPixel ? previous[i - bytesPerPixel] : 0;
            row[i] += filter switch
            {
                1 => (byte)left,
                2 => (byte)up,
                3 => (byte)((left + up) / 2),
                4 => (byte)Paeth(left, up, upLeft),
                _ => 0,
            };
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
