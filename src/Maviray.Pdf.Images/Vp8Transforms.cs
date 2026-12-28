namespace Maviray.Pdf.Imaging;

/// <summary>
/// The transforms that turn a block's coefficients back into samples (RFC 6386, section 14). They calculate in 32 bits, and keep
/// 16 of each coefficient, so that coefficients larger than any encoder writes give what libwebp's plain code gives (WP-03).
/// </summary>
internal static class Vp8Transforms
{
    /// <summary>
    /// Undoes the transform of the second-order block (section 14.3), which has the DC of each of the 16 blocks of luma, and puts
    /// each into its block in <paramref name="coefficients"/>. Gives a bit for each block whose DC isn't 0, the lowest for the
    /// first.
    /// </summary>
    public static int SpreadDc(ReadOnlySpan<short> secondOrder, Span<short> coefficients)
    {
        Span<int> half = stackalloc int[16];
        for (var i = 0; i < 4; i++)
        {
            var outer = secondOrder[i] + secondOrder[12 + i];
            var inner = secondOrder[4 + i] + secondOrder[8 + i];
            var outerLess = secondOrder[i] - secondOrder[12 + i];
            var innerLess = secondOrder[4 + i] - secondOrder[8 + i];
            half[i] = outer + inner;
            half[4 + i] = outerLess + innerLess;
            half[8 + i] = outer - inner;
            half[12 + i] = outerLess - innerLess;
        }

        var coded = 0;
        for (var i = 0; i < 16; i += 4)
        {
            var outer = half[i] + half[i + 3] + 3;
            var inner = half[i + 1] + half[i + 2];
            var outerLess = half[i] - half[i + 3] + 3;
            var innerLess = half[i + 1] - half[i + 2];
            coded |= Put(coefficients, i, outer + inner);
            coded |= Put(coefficients, i + 1, outerLess + innerLess);
            coded |= Put(coefficients, i + 2, outer - inner);
            coded |= Put(coefficients, i + 3, outerLess - innerLess);
        }

        return coded;
    }

    /// <summary>Undoes a block's transform (section 14.4), and adds the result to the 4 by 4 samples at <paramref name="at"/>, in
    /// rows of <see cref="Vp8Plane.BlockStride"/>.</summary>
    public static void AddTo(Span<byte> samples, int at, ReadOnlySpan<short> coefficients)
    {
        Span<int> half = stackalloc int[16];
        for (var i = 0; i < 4; i++)
        {
            var even = coefficients[i] + coefficients[8 + i];
            var evenLess = coefficients[i] - coefficients[8 + i];
            var odd = ByCosine(coefficients[4 + i]) + BySine(coefficients[12 + i]);
            var oddLess = BySine(coefficients[4 + i]) - ByCosine(coefficients[12 + i]);
            half[i] = even + odd;
            half[4 + i] = evenLess + oddLess;
            half[8 + i] = evenLess - oddLess;
            half[12 + i] = even - odd;
        }

        for (var i = 0; i < 16; i += 4)
        {
            var even = half[i] + half[i + 2] + 4;
            var evenLess = half[i] - half[i + 2] + 4;
            var odd = ByCosine(half[i + 1]) + BySine(half[i + 3]);
            var oddLess = BySine(half[i + 1]) - ByCosine(half[i + 3]);
            var row = samples.Slice(at + (i / 4 * Vp8Plane.BlockStride), 4);
            row[0] = Clamp(row[0] + ((even + odd) >> 3));
            row[1] = Clamp(row[1] + ((evenLess + oddLess) >> 3));
            row[2] = Clamp(row[2] + ((evenLess - oddLess) >> 3));
            row[3] = Clamp(row[3] + ((even - odd) >> 3));
        }
    }

    /// <summary>The nearest sample to a value.</summary>
    public static byte Clamp(int value) => (byte)Math.Clamp(value, 0, 255);

    // Times the square root of 2 and the cosine, and the sine, of an eighth of pi, in 65,536ths.
    private static int ByCosine(int value) => value + ((value * 20_091) >> 16);

    private static int BySine(int value) => (value * 35_468) >> 16;

    private static int Put(Span<short> coefficients, int block, int value)
    {
        var dc = (short)(value >> 3);
        coefficients[block * Vp8Macroblock.BlockLength] = dc;
        return dc == 0 ? 0 : 1 << block;
    }
}
