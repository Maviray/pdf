namespace Maviray.Pdf.Tests.Imaging;

/// <summary>Writes the data of a WebP's <c>ALPH</c> chunk (P4.12 plan, Task 4), by RFC 9649, section 2.7.1.2.</summary>
internal static class TestWebPAlpha
{
    // The header of lossless data, which a compressed alpha leaves out.
    private const int LosslessHeaderLength = 5;

    /// <summary>The chunk's data.</summary>
    /// <param name="alphas">The alphas, row by row from the top.</param>
    /// <param name="width">The alphas in a row.</param>
    /// <param name="filter">What each alpha is less: 0 nothing, 1 the one to its left, 2 the one above it, 3 a gradient of both.</param>
    /// <param name="compressed">Whether they are the green of a lossless image, or stored as they are.</param>
    /// <param name="others">The four bits above the filter: the preprocessing, and the two that have no use yet.</param>
    public static byte[] Data(byte[] alphas, int width, int filter = 0, bool compressed = false, int others = 0)
    {
        var filtered = new byte[alphas.Length];
        for (var i = 0; i < alphas.Length; i++)
        {
            var (x, y) = (i % width, i / width);
            var left = x == 0 ? 0 : alphas[i - 1];
            var above = y == 0 ? 0 : alphas[i - width];
            var predicted = (filter, x, y) switch
            {
                (0, _, _) or (_, 0, 0) => 0,
                (_, _, 0) => left,
                (_, 0, _) => above,
                (1, _, _) => left,
                (2, _, _) => above,
                _ => Math.Clamp(left + above - alphas[i - width - 1], 0, 255),
            };
            filtered[i] = (byte)(alphas[i] - predicted);
        }

        var data = compressed
            ? new TestVp8lWriter(width, alphas.Length / width, [.. filtered.Select(value => 0xFF000000 | ((uint)value << 8))]).Build()[LosslessHeaderLength..]
            : filtered;
        return [(byte)((others << 4) | (filter << 2) | (compressed ? 1 : 0)), .. data];
    }
}
