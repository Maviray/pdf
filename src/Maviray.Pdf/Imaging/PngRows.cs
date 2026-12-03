using System.IO.Compression;
using System.Runtime.InteropServices;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// Inflates a PNG's image data and unfilters its rows, pass by pass, keeping only the row before (P2.12 plan). The call's
/// check and the decoder both read the rows through it. Inflating stops one byte past the last row: a byte there is
/// damage, and its absence means the zlib stream ended, with its Adler-32 checked (ruling 4).
/// </summary>
internal static class PngRows
{
    /// <exception cref="InvalidDataException">The data isn't zlib data, ends early, runs past the last row, or has a row
    /// with an unknown filter type.</exception>
    public static void Read(PngHeader header, ReadOnlyMemory<byte> zlib, RowAction each)
    {
        ArgumentNullException.ThrowIfNull(each);
        using var compressed = MemoryMarshal.TryGetArray(zlib, out var segment)
            ? new MemoryStream(segment.Array!, segment.Offset, segment.Count, writable: false)
            : new MemoryStream(zlib.ToArray(), writable: false);
        using var inflater = new ZLibStream(compressed, CompressionMode.Decompress);
        var rowNumber = 0;
        var passes = header.Interlaced ? Adam7.Passes : 1;
        Span<byte> filter = stackalloc byte[1];
        for (var pass = 0; pass < passes; pass++)
        {
            var (width, height) = header.Interlaced ? Adam7.PassSize(pass, header.Width, header.Height) : (header.Width, header.Height);
            if (width == 0 || height == 0)
            {
                continue;
            }

            var length = checked((int)header.RowBytes(width));
            var previous = new byte[length];
            var current = new byte[length];
            for (var row = 0; row < height; row++)
            {
                rowNumber++;
                if (Fill(inflater, filter) < 1 || Fill(inflater, current) < length)
                {
                    throw Damaged("its image data ends before its last row");
                }

                if (filter[0] > 4)
                {
                    throw Damaged($"its row {rowNumber} has filter type {filter[0]}, and PNG's are 0 to 4");
                }

                Unfilter(filter[0], current, previous, header.BytesPerPixel);
                each(pass, row, current);
                (previous, current) = (current, previous);
            }
        }

        if (Fill(inflater, filter) > 0)
        {
            throw Damaged("its image data runs past its last row");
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

    // Reads until the span is full or the stream ends; zlib's own errors become the PNG's.
    private static int Fill(ZLibStream inflater, Span<byte> buffer)
    {
        var total = 0;
        try
        {
            while (total < buffer.Length)
            {
                var read = inflater.Read(buffer[total..]);
                if (read == 0)
                {
                    break;
                }

                total += read;
            }
        }
        catch (InvalidDataException error)
        {
            throw new InvalidDataException("The PNG is damaged: its image data isn't zlib data.", error);
        }

        return total;
    }

    private static InvalidDataException Damaged(string problem) => new($"The PNG is damaged: {problem}.");
}
