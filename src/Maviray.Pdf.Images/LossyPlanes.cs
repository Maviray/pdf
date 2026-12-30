namespace Maviray.Pdf.Imaging;

/// <summary>
/// The luma and the chroma of a lossy WebP with transparent pixels, whole, as the JPEG that it is written as takes them. What
/// nobody sees has the value of the nearest that is seen, so that no viewer mixes another colour into the edge (spec IF-03).
/// </summary>
internal sealed class LossyPlanes
{
    private readonly byte[][] _planes;

    /// <summary>Reads the planes and fills them in.</summary>
    /// <param name="rows">The picture, no row of whose luma or chroma has been asked for.</param>
    /// <param name="alphas">The canvas's alphas, a byte a pixel.</param>
    /// <param name="width">The canvas's width in pixels.</param>
    public LossyPlanes(LossyRows rows, byte[] alphas, int width)
    {
        // Two by two pixels share their chroma, which is seen when any of them is.
        var height = alphas.Length / width;
        var half = (width + 1) / 2;
        var seen = new byte[half * ((height + 1) / 2)];
        for (var i = 0; i < alphas.Length; i++)
        {
            seen[(i / width / 2 * half) + (i % width / 2)] |= alphas[i];
        }

        var (luma, blue, red) = (new byte[alphas.Length], new byte[seen.Length], new byte[seen.Length]);
        for (var y = 0; y < height; y++)
        {
            rows.CopyPlane(0, y, luma.AsSpan(y * width, width));
            if (y % 2 == 0)
            {
                rows.CopyPlane(1, y / 2, blue.AsSpan(y / 2 * half, half));
                rows.CopyPlane(2, y / 2, red.AsSpan(y / 2 * half, half));
            }
        }

        HiddenColours.Spread(alphas, width, luma);
        HiddenColours.Spread(seen, 1, half, (from, to) => (blue[to], red[to]) = (blue[from], red[from]));
        _planes = [luma, blue, red];
    }

    /// <summary>A row of a plane, as <see cref="PlaneRow"/> has it.</summary>
    /// <param name="component">0 for luma, 1 for blue chroma and 2 for red.</param>
    /// <param name="row">The row, from 0 at the top.</param>
    /// <param name="samples">Takes the row.</param>
    public void CopyRow(int component, int row, Span<byte> samples) =>
        _planes[component].AsSpan(row * samples.Length, samples.Length).CopyTo(samples);
}
