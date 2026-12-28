namespace Maviray.Pdf.Imaging;

/// <summary>
/// The colours of an image's fully transparent pixels. Nobody sees them, but a JPEG mixes them into the visible pixels beside
/// them.
/// </summary>
internal static class HiddenColours
{
    // A step to the side, and one across a corner, whose lengths are nearly as 3 is to 4.
    private const int Side = 3;
    private const int Corner = 4;

    // Beyond the furthest that is told apart, about 80 pixels, any visible colour will do.
    private const byte Furthest = 254;
    private const byte Unreached = 255;

    /// <summary>Gives each transparent pixel the colour of the visible one nearest to it. An image without a visible pixel stays
    /// as it is.</summary>
    /// <param name="rgb">The colours, 3 bytes for each pixel.</param>
    /// <param name="alphas">The alphas, 1 byte for each pixel.</param>
    /// <param name="width">The image's width in pixels.</param>
    public static void Spread(Span<byte> rgb, ReadOnlySpan<byte> alphas, int width)
    {
        var distances = new byte[alphas.Length];
        for (var i = 0; i < distances.Length; i++)
        {
            distances[i] = alphas[i] == 0 ? Unreached : (byte)0;
        }

        // The nearest visible pixel is reached from the left and from above, or from the right and from below.
        for (var i = 0; i < distances.Length; i++)
        {
            Take(rgb, distances, width, i, -1);
        }

        for (var i = distances.Length - 1; i >= 0; i--)
        {
            Take(rgb, distances, width, i, 1);
        }
    }

    // Takes the colour of the neighbour that is nearest to a visible pixel, of the one beside it and the three in the row
    // above, or below.
    private static void Take(Span<byte> rgb, byte[] distances, int width, int pixel, int direction)
    {
        if (distances[pixel] == 0)
        {
            return;
        }

        var x = pixel % width;
        var (hasBefore, hasAfter) = direction < 0 ? (x > 0, x < width - 1) : (x < width - 1, x > 0);
        var next = pixel + (direction * width);
        var hasNext = next >= 0 && next < distances.Length;
        var from = pixel;
        Try(hasBefore, pixel + direction, Side);
        Try(hasNext, next, Side);
        Try(hasNext && hasBefore, next + direction, Corner);
        Try(hasNext && hasAfter, next - direction, Corner);
        if (from != pixel)
        {
            rgb.Slice(3 * from, 3).CopyTo(rgb[(3 * pixel)..]);
        }

        void Try(bool isThere, int neighbour, int step)
        {
            if (isThere && distances[neighbour] != Unreached && Math.Min(distances[neighbour] + step, Furthest) < distances[pixel])
            {
                distances[pixel] = (byte)Math.Min(distances[neighbour] + step, Furthest);
                from = neighbour;
            }
        }
    }
}
