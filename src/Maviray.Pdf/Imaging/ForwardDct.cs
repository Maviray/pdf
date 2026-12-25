using static Maviray.Pdf.Imaging.DctConstants;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// The forward DCT of a JPEG's block, with its quantization (spec JE-02): <see cref="InverseDct"/>'s passes transposed, with
/// the same constants (P4.7 plan, ruling 6).
/// </summary>
internal static class ForwardDct
{
    /// <summary>
    /// Writes the 64 quantized <paramref name="coefficients"/> of a block, in zigzag order, from its
    /// <paramref name="samples"/>, 8 rows of 8, less 128 each (T.81, A.3.1), and its <paramref name="quantizers"/>, in zigzag
    /// order and over 0. Each is rounded to the nearest, a half away from 0 (A.3.4). With samples of 8 bits no sum passes
    /// 2^42.
    /// </summary>
    public static void Transform(ReadOnlySpan<short> samples, ReadOnlySpan<ushort> quantizers, Span<short> coefficients)
    {
        Span<long> block = stackalloc long[InverseDct.BlockSize];
        for (var i = 0; i < block.Length; i++)
        {
            block[i] = samples[i];
        }

        for (var row = 0; row < 8; row++)
        {
            Pass(block[(row * 8)..], 1);
        }

        for (var column = 0; column < 8; column++)
        {
            Pass(block[column..], 8);
        }

        for (var k = 0; k < block.Length; k++)
        {
            var value = block[Natural[k]];
            var divisor = (long)quantizers[k] << ScaleBits;
            var rounded = (short)((Math.Abs(value) + (divisor >> 1)) / divisor);
            coefficients[k] = value < 0 ? (short)-rounded : rounded;
        }
    }

    // One pass over 8 values, step apart, in place.
    private static void Pass(Span<long> values, int step)
    {
        var (s0, s1, s2, s3) = (values[0], values[step], values[2 * step], values[3 * step]);
        var (s4, s5, s6, s7) = (values[4 * step], values[5 * step], values[6 * step], values[7 * step]);
        var (a0, a1, a2, a3) = (s0 + s7, s1 + s6, s2 + s5, s3 + s4);
        var (d0, d1, d2, d3) = (s0 - s7, s1 - s6, s2 - s5, s3 - s4);

        var (e0, e1, e2, e3) = (a0 + a3, a1 + a2, a1 - a2, a0 - a3);
        var z = (e2 + e3) * C6;
        values[0] = (e0 + e1) << FractionBits;
        values[2 * step] = z + (e3 * C2MinusC6);
        values[4 * step] = (e0 - e1) << FractionBits;
        values[6 * step] = z - (e2 * C2PlusC6);

        var z5 = (d0 + d1 + d2 + d3) * C3;
        var z1 = (d0 + d3) * C3MinusC7;
        var z2 = (d1 + d2) * C1PlusC3;
        var z3 = z5 - ((d1 + d3) * C3PlusC5);
        var z4 = z5 - ((d0 + d2) * C3MinusC5);
        values[step] = (d0 * Odd1) - z1 + z4;
        values[3 * step] = (d1 * Odd3) - z2 + z3;
        values[5 * step] = (d2 * Odd5) - z2 + z4;
        values[7 * step] = (d3 * Odd7) - z1 + z3;
    }
}
