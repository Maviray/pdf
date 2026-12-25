namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// The DCT of T.81, A.3.3, in doubles, for the tests of the library's integer ones. Its zigzag order is a path written
/// out, so it shares no table with the library.
/// </summary>
internal static class ExactDct
{
    /// <summary>The place in a block, row by row, of each zigzag position (T.81, Figure 5).</summary>
    public static IReadOnlyList<int> Zigzag { get; } = [.. ZigzagPath()];

    /// <summary>The basis function of the coefficient at zigzag position <paramref name="k"/>, at place <paramref name="i"/>.</summary>
    public static double Basis(int k, int i)
    {
        var (v, u) = Math.DivRem(Zigzag[k], 8);
        var (y, x) = Math.DivRem(i, 8);
        var scale = (u == 0 ? Math.Sqrt(0.5) : 1) * (v == 0 ? Math.Sqrt(0.5) : 1) / 4;
        return scale * Math.Cos((((2 * x) + 1) * u * Math.PI) / 16) * Math.Cos((((2 * y) + 1) * v * Math.PI) / 16);
    }

    /// <summary>The samples, row by row and with the level shift of A.3.1 undone, of coefficients in zigzag order.</summary>
    public static double[] Inverse(short[] coefficients, int quantizer) =>
        [.. Enumerable.Range(0, 64).Select(i => 128 + Enumerable.Range(0, 64).Sum(k => Basis(k, i) * coefficients[k] * quantizer))];

    /// <summary>The coefficients, in zigzag order, of samples less 128, row by row.</summary>
    public static double[] Forward(short[] samples) =>
        [.. Enumerable.Range(0, 64).Select(k => Enumerable.Range(0, 64).Sum(i => Basis(k, i) * samples[i]))];

    private static IEnumerable<int> ZigzagPath()
    {
        for (var diagonal = 0; diagonal < 15; diagonal++)
        {
            for (var step = 0; step <= diagonal; step++)
            {
                var (row, column) = diagonal % 2 == 0 ? (diagonal - step, step) : (step, diagonal - step);
                if (row < 8 && column < 8)
                {
                    yield return (row * 8) + column;
                }
            }
        }
    }
}
