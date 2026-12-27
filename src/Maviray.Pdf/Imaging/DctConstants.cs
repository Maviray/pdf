namespace Maviray.Pdf.Imaging;

/// <summary>
/// What <see cref="InverseDct"/> and <see cref="ForwardDct"/> share: the constants of the algorithm of Loeffler, Ligtenberg
/// and Moschytz (1989), in its version with 12 multiplications a pass, where no path has two; and the zigzag order. Both
/// passes of each keep every bit in 64-bit integers, so what they give is rounded once, and is the same on every platform.
/// </summary>
internal static class DctConstants
{
    public const int FractionBits = 13;

    /// <summary>Each pass scales by the square root of 8, so the two by 8, besides their constants' fractional bits.</summary>
    public const int ScaleBits = (2 * FractionBits) + 3;

    // With c(n) the cosine of n * pi / 16, times the square root of 2 and 2^13 (P4.6 plan, ruling 10).
    public const long C6 = 4433;
    public const long C2PlusC6 = 15137;
    public const long C2MinusC6 = 6270;
    public const long C3 = 9633;
    public const long C3MinusC7 = 7373;
    public const long C1PlusC3 = 20995;
    public const long C3PlusC5 = 16069;
    public const long C3MinusC5 = 3196;
    public const long Odd7 = 2446; // -c1 + c3 + c5 - c7
    public const long Odd5 = 16819; // c1 + c3 - c5 + c7
    public const long Odd3 = 25172; // c1 + c3 + c5 - c7
    public const long Odd1 = 12299; // c1 + c3 - c5 - c7

    /// <summary>The place in the block, row by row, of each zigzag position (T.81, Figure A.6).</summary>
    public static ReadOnlySpan<byte> Natural =>
    [
        0, 1, 8, 16, 9, 2, 3, 10, 17, 24, 32, 25, 18, 11, 4, 5,
        12, 19, 26, 33, 40, 48, 41, 34, 27, 20, 13, 6, 7, 14, 21, 28,
        35, 42, 49, 56, 57, 50, 43, 36, 29, 22, 15, 23, 30, 37, 44, 51,
        58, 59, 52, 45, 38, 31, 39, 46, 53, 60, 61, 54, 47, 55, 62, 63,
    ];
}
