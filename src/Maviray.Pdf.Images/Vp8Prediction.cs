namespace Maviray.Pdf.Imaging;

/// <summary>Predicts samples from those above them and to their left (RFC 6386, section 12). Those are in the same span, in rows of
/// <see cref="Vp8Plane.BlockStride"/>.</summary>
internal static class Vp8Prediction
{
    private const int Stride = Vp8Plane.BlockStride;

    // What adding this to a position in a subblock's edge picks: the mean of three samples, not that of two.
    private const int S = 16;

    // Where the samples of a subblock come from, for each mode from Vertical on. The edge goes up on the left and then across the
    // top: 1 to 4 are the samples to the left from the lowest, 5 is the corner and 6 to 13 are those above. 0 and 14 repeat their
    // neighbours. A number is the mean of the sample there and the next one, and with S that of the sample there, counted twice,
    // and both of its neighbours.
    private static ReadOnlySpan<byte> Directions =>
    [
        // Vertical
        S + 6, S + 7, S + 8, S + 9,
        S + 6, S + 7, S + 8, S + 9,
        S + 6, S + 7, S + 8, S + 9,
        S + 6, S + 7, S + 8, S + 9,

        // Horizontal
        S + 4, S + 4, S + 4, S + 4,
        S + 3, S + 3, S + 3, S + 3,
        S + 2, S + 2, S + 2, S + 2,
        S + 1, S + 1, S + 1, S + 1,

        // LeftDown
        S + 7, S + 8, S + 9, S + 10,
        S + 8, S + 9, S + 10, S + 11,
        S + 9, S + 10, S + 11, S + 12,
        S + 10, S + 11, S + 12, S + 13,

        // RightDown
        S + 5, S + 6, S + 7, S + 8,
        S + 4, S + 5, S + 6, S + 7,
        S + 3, S + 4, S + 5, S + 6,
        S + 2, S + 3, S + 4, S + 5,

        // VerticalRight
        5, 6, 7, 8,
        S + 5, S + 6, S + 7, S + 8,
        S + 4, 5, 6, 7,
        S + 3, S + 5, S + 6, S + 7,

        // VerticalLeft
        6, 7, 8, 9,
        S + 7, S + 8, S + 9, S + 10,
        7, 8, 9, S + 11,
        S + 8, S + 9, S + 10, S + 12,

        // HorizontalDown
        4, S + 5, S + 6, S + 7,
        3, S + 4, 4, S + 5,
        2, S + 3, 3, S + 4,
        1, S + 2, 2, S + 3,

        // HorizontalUp
        3, S + 3, 2, S + 2,
        2, S + 2, 1, S + 1,
        1, S + 1, 0, 0,
        0, 0, 0, 0,
    ];

    /// <summary>Predicts a macroblock's samples of one plane (sections 12.2 and 12.3).</summary>
    /// <param name="block">The macroblock. It starts with the corner and the row above, and each row with the sample to its
    /// left.</param>
    /// <param name="size">The side of the macroblock in samples: 16, or 8 for chroma.</param>
    /// <param name="mode">One of the first four modes.</param>
    /// <param name="hasAbove">Whether the row above is part of the image, which only the average asks.</param>
    /// <param name="hasLeft">Whether the samples to the left are part of the image.</param>
    public static void Whole(Span<byte> block, int size, Vp8Mode mode, bool hasAbove, bool hasLeft)
    {
        var above = block.Slice(1, size);
        var average = mode == Vp8Mode.Dc ? Average(block, size, hasAbove, hasLeft) : default;
        for (var y = 1; y <= size; y++)
        {
            var left = block[y * Stride];
            var row = block.Slice((y * Stride) + 1, size);
            switch (mode)
            {
                case Vp8Mode.Dc:
                    row.Fill(average);
                    break;
                case Vp8Mode.Vertical:
                    above.CopyTo(row);
                    break;
                case Vp8Mode.Horizontal:
                    row.Fill(left);
                    break;
                default:
                    AddDifference(row, above, left - block[0]);
                    break;
            }
        }
    }

    /// <summary>Predicts the 4 by 4 samples at <paramref name="at"/> (section 12.3). The row above them goes on for 4 more to the
    /// right.</summary>
    public static void Subblock(Span<byte> block, int at, Vp8Mode mode)
    {
        var above = block.Slice(at - Stride, 8);
        var corner = block[at - Stride - 1];
        if (mode == Vp8Mode.TrueMotion)
        {
            for (var y = 0; y < 4; y++)
            {
                AddDifference(block.Slice(at + (y * Stride), 4), above[..4], block[at + (y * Stride) - 1] - corner);
            }

            return;
        }

        Span<byte> edge = stackalloc byte[15];
        for (var y = 0; y < 4; y++)
        {
            edge[4 - y] = block[at + (y * Stride) - 1];
        }

        edge[0] = edge[1];
        edge[5] = corner;
        above.CopyTo(edge[6..]);
        edge[14] = edge[13];
        if (mode == Vp8Mode.Dc)
        {
            var sum = 4;
            for (var i = 0; i < 4; i++)
            {
                sum += edge[1 + i] + edge[6 + i];
            }

            for (var y = 0; y < 4; y++)
            {
                block.Slice(at + (y * Stride), 4).Fill((byte)(sum >> 3));
            }

            return;
        }

        Span<byte> means = stackalloc byte[2 * S];
        for (var i = 0; i < 14; i++)
        {
            means[i] = (byte)((edge[i] + edge[i + 1] + 1) >> 1);
            means[S + i] = (byte)((edge[Math.Max(i - 1, 0)] + (2 * edge[i]) + edge[i + 1] + 2) >> 2);
        }

        var from = Directions.Slice((mode - Vp8Mode.Vertical) * 16, 16);
        for (var i = 0; i < 16; i++)
        {
            block[at + (i / 4 * Stride) + (i % 4)] = means[from[i]];
        }
    }

    private static void AddDifference(Span<byte> row, ReadOnlySpan<byte> above, int difference)
    {
        for (var x = 0; x < row.Length; x++)
        {
            row[x] = Vp8Transforms.Clamp(above[x] + difference);
        }
    }

    // Of the samples that are part of the image, or 128.
    private static byte Average(ReadOnlySpan<byte> block, int size, bool hasAbove, bool hasLeft)
    {
        var count = (hasAbove ? size : 0) + (hasLeft ? size : 0);
        var sum = count / 2;
        for (var i = 1; i <= size; i++)
        {
            sum += (hasAbove ? block[i] : 0) + (hasLeft ? block[i * Stride] : 0);
        }

        return count == 0 ? (byte)128 : (byte)(sum / count);
    }
}
