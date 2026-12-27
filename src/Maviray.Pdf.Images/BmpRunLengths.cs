namespace Maviray.Pdf.Imaging;

/// <summary>
/// Reads a BMP's run lengths, <c>RLE8</c> and <c>RLE4</c>, from the bottom row: pairs of a count and a colour, or of 0 and a
/// code, which ends the row, ends the bitmap, moves on, or gives a number of pixels as they are.
/// </summary>
internal static class BmpRunLengths
{
    /// <summary>
    /// Walks the run lengths from <paramref name="start"/> to the image's last pixel or the bitmap's end, and returns the
    /// byte after them. Each colour is checked, and written to <paramref name="rows"/> when it is given: the image's rows from
    /// the top, of <paramref name="rowBytes"/> each, which must hold zeros, the index of the pixels that the data skips.
    /// </summary>
    /// <exception cref="InvalidDataException">The run lengths are damaged.</exception>
    public static int Read(ReadOnlySpan<byte> data, int start, BmpHeader header, byte[]? rows, int rowBytes)
    {
        ArgumentNullException.ThrowIfNull(header);
        var (width, height) = (header.Width, header.Height);
        var (x, y, at) = (0, 0, start);
        while (y < height && !(y == height - 1 && x == width))
        {
            var code = at;
            var pair = Take(data, ref at, 2);
            var (count, value) = (pair[0], pair[1]);
            switch (count, value)
            {
                case (0, 0):
                    (x, y) = (0, y + 1);
                    break;
                case (0, 1):
                    return at;
                case (0, 2):
                    var move = Take(data, ref at, 2);
                    if (move[0] > width - x || move[1] >= height - y)
                    {
                        throw PastTheImage(code);
                    }

                    (x, y) = (x + move[0], y + move[1]);
                    break;
                default:
                    var length = count == 0 ? value : count;
                    if (length > width - x)
                    {
                        throw PastTheImage(code);
                    }

                    // As they are, to a whole number of words; or one colour, or with 4 bits two in turn.
                    var stored = count == 0 ? Take(data, ref at, ((length * header.Bits) + 15) / 16 * 2) : pair[1..];
                    for (var i = 0; i < length; i++)
                    {
                        var index = header.Bits == 8
                            ? stored[count == 0 ? i : 0]
                            : (byte)((stored[count == 0 ? i / 2 : 0] >> (i % 2 == 0 ? 4 : 0)) & 0xF);
                        if (index >= header.Colours)
                        {
                            throw BmpImage.PastThePalette(index, header.Colours);
                        }

                        if (rows is not null)
                        {
                            // No pixel is written twice, since the data moves only to the right and up.
                            var bit = (x + i) * header.Bits;
                            rows[((height - 1 - y) * rowBytes) + (bit / 8)] |= (byte)(index << (8 - header.Bits - (bit % 8)));
                        }
                    }

                    x += length;
                    break;
            }
        }

        return at;
    }

    private static ReadOnlySpan<byte> Take(ReadOnlySpan<byte> data, ref int at, int length)
    {
        if (length > data.Length - at)
        {
            throw BmpImage.Damaged("its run lengths end before the image does");
        }

        at += length;
        return data.Slice(at - length, length);
    }

    private static InvalidDataException PastTheImage(int at) => BmpImage.Damaged($"its run lengths go past the image at byte {at}");
}
