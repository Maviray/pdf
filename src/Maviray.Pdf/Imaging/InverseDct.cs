namespace Maviray.Pdf.Imaging;

/// <summary>
/// The inverse DCT of a JPEG's block (spec JD-03): the algorithm of Loeffler, Ligtenberg and Moschytz (1989), in its
/// version with 12 multiplications a pass, where no path has two. Its constants have 13 fractional bits, and both passes
/// keep every bit in 64-bit integers, so each sample is rounded once, and is the same on every platform.
/// </summary>
internal static class InverseDct
{
    /// <summary>The number of coefficients, and of samples, in a block.</summary>
    public const int BlockSize = 64;

    private const int FractionBits = 13;

    // Each pass scales by the square root of 8, so the two by 8.
    private const int ScaleBits = (2 * FractionBits) + 3;

    // With c(n) the cosine of n * pi / 16, times the square root of 2 and 2^13 (P4.6 plan, ruling 10).
    private const long C6 = 4433;
    private const long C2PlusC6 = 15137;
    private const long C2MinusC6 = 6270;
    private const long C3 = 9633;
    private const long C3MinusC7 = 7373;
    private const long C1PlusC3 = 20995;
    private const long C3PlusC5 = 16069;
    private const long C3MinusC5 = 3196;
    private const long Odd7 = 2446; // -c1 + c3 + c5 - c7
    private const long Odd5 = 16819; // c1 + c3 - c5 + c7
    private const long Odd3 = 25172; // c1 + c3 + c5 - c7
    private const long Odd1 = 12299; // c1 + c3 - c5 - c7

    // The place in the block, row by row, of each zigzag position (T.81, Figure A.6).
    private static ReadOnlySpan<byte> Natural =>
    [
        0, 1, 8, 16, 9, 2, 3, 10, 17, 24, 32, 25, 18, 11, 4, 5,
        12, 19, 26, 33, 40, 48, 41, 34, 27, 20, 13, 6, 7, 14, 21, 28,
        35, 42, 49, 56, 57, 50, 43, 36, 29, 22, 15, 23, 30, 37, 44, 51,
        58, 59, 52, 45, 38, 31, 39, 46, 53, 60, 61, 54, 47, 55, 62, 63,
    ];

    /// <summary>
    /// Writes the 8 rows of 8 samples of a block, <paramref name="stride"/> apart, from its quantized
    /// <paramref name="coefficients"/> and their <paramref name="quantizers"/>, 64 of each in zigzag order. With
    /// coefficients of 12 bits, any quantizers are safe: a product is under 2^27, and then no sum reaches 2^62.
    /// </summary>
    public static void Transform(ReadOnlySpan<short> coefficients, ReadOnlySpan<ushort> quantizers, Span<byte> samples, int stride)
    {
        Span<long> block = stackalloc long[BlockSize];
        for (var k = 0; k < BlockSize; k++)
        {
            block[Natural[k]] = (long)coefficients[k] * quantizers[k];
        }

        for (var column = 0; column < 8; column++)
        {
            Pass(block[column..], 8);
        }

        for (var row = 0; row < 8; row++)
        {
            var values = block.Slice(row * 8, 8);
            Pass(values, 1);
            var output = samples.Slice(row * stride, 8);
            for (var x = 0; x < 8; x++)
            {
                // The level shift of 128 (T.81, A.3.1), and half a sample to round to the nearest.
                var sample = (values[x] + (128L << ScaleBits) + (1L << (ScaleBits - 1))) >> ScaleBits;
                output[x] = (byte)Math.Clamp(sample, 0, 255);
            }
        }
    }

    // One pass over 8 values, step apart, in place.
    private static void Pass(Span<long> values, int step)
    {
        var (x0, x1, x2, x3) = (values[0], values[step], values[2 * step], values[3 * step]);
        var (x4, x5, x6, x7) = (values[4 * step], values[5 * step], values[6 * step], values[7 * step]);

        var z = (x2 + x6) * C6;
        var t2 = z - (x6 * C2PlusC6);
        var t3 = z + (x2 * C2MinusC6);
        var t0 = (x0 + x4) << FractionBits;
        var t1 = (x0 - x4) << FractionBits;
        var (e0, e1, e2, e3) = (t0 + t3, t1 + t2, t1 - t2, t0 - t3);

        var z5 = (x1 + x3 + x5 + x7) * C3;
        var z1 = (x1 + x7) * C3MinusC7;
        var z2 = (x3 + x5) * C1PlusC3;
        var z3 = z5 - ((x3 + x7) * C3PlusC5);
        var z4 = z5 - ((x1 + x5) * C3MinusC5);
        var o0 = (x7 * Odd7) - z1 + z3;
        var o1 = (x5 * Odd5) - z2 + z4;
        var o2 = (x3 * Odd3) - z2 + z3;
        var o3 = (x1 * Odd1) - z1 + z4;

        values[0] = e0 + o3;
        values[step] = e1 + o2;
        values[2 * step] = e2 + o1;
        values[3 * step] = e3 + o0;
        values[4 * step] = e3 - o0;
        values[5 * step] = e2 - o1;
        values[6 * step] = e1 - o2;
        values[7 * step] = e0 - o3;
    }
}
