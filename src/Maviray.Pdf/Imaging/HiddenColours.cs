namespace Maviray.Pdf.Imaging;

/// <summary>
/// The colours of an image's fully transparent pixels. Nobody sees them, but a JPEG mixes them into the visible pixels beside
/// them, and so does a viewer that scales the colours apart from the mask.
/// </summary>
internal static class HiddenColours
{
    // A step to the side, and one across a corner, whose lengths are nearly as 3 is to 4.
    private const int Side = 3;
    private const int Corner = 4;

    // Beyond the furthest that is told apart, about 80 pixels, any visible colour will do.
    private const byte Furthest = 254;
    private const byte Unreached = 255;

    /// <summary>Gives each fully transparent pixel the colour of the visible one nearest to it. An image without a visible pixel
    /// stays as it is.</summary>
    /// <param name="alphas">The alphas, row by row.</param>
    /// <param name="alphaBytes">The bytes of an alpha: 1 or 2.</param>
    /// <param name="width">The image's width in pixels.</param>
    /// <param name="copy">Gives a pixel the colour of another: the other's number, and then its own.</param>
    /// <exception cref="ArgumentNullException"><paramref name="copy"/> is null.</exception>
    public static void Spread(ReadOnlySpan<byte> alphas, int alphaBytes, int width, Action<int, int> copy)
    {
        ArgumentNullException.ThrowIfNull(copy);

        // An alpha of 0 has a byte of 0, whatever its size, and most images have none.
        if (!alphas.Contains((byte)0))
        {
            return;
        }

        var distances = new byte[alphas.Length / alphaBytes];
        for (var i = 0; i < distances.Length; i++)
        {
            distances[i] = (alphas[i * alphaBytes] | alphas[((i + 1) * alphaBytes) - 1]) == 0 ? Unreached : (byte)0;
        }

        // The nearest visible pixel is reached from the left and from above, or from the right and from below.
        for (var i = 0; i < distances.Length; i++)
        {
            Take(distances, width, i, -1, copy);
        }

        for (var i = distances.Length - 1; i >= 0; i--)
        {
            Take(distances, width, i, 1, copy);
        }
    }

    /// <summary>The same for an image whose pixels have whole bytes, with an alpha of 1 byte each.</summary>
    /// <param name="alphas">The alphas, row by row.</param>
    /// <param name="width">The image's width in pixels.</param>
    /// <param name="colours">The colours, each pixel's bytes together.</param>
    public static void Spread(byte[] alphas, int width, byte[] colours)
    {
        var size = colours.Length / alphas.Length;
        Spread(alphas, 1, width, (from, to) => colours.AsSpan(size * from, size).CopyTo(colours.AsSpan(size * to)));
    }

    /// <summary>The same for a decoded image. A pixel has whole bytes, or one channel of 1, 2 or 4 bits.</summary>
    /// <param name="alphas">The mask, as <paramref name="layout"/> says.</param>
    /// <param name="colours">The samples, as <paramref name="layout"/> says.</param>
    /// <param name="layout">How both are stored, with a mask.</param>
    public static void Spread(byte[] alphas, byte[] colours, SampleLayout layout)
    {
        var (bits, width, rowBytes) = (layout.Channels * layout.BitDepth, layout.Width, (int)layout.RowBytes);
        Spread(alphas, layout.MaskBits / 8, width, bits >= 8 ? CopyBytes : CopyBits);

        void CopyBytes(int from, int to) => colours.AsSpan(from * (bits / 8), bits / 8).CopyTo(colours.AsSpan(to * (bits / 8)));

        void CopyBits(int from, int to)
        {
            var (source, sourceShift) = Place(from);
            var (target, targetShift) = Place(to);
            var ones = (1 << bits) - 1;
            var value = (colours[source] >> sourceShift) & ones;
            colours[target] = (byte)((colours[target] & ~(ones << targetShift)) | (value << targetShift));
        }

        // Each row starts with a byte of its own, and its first pixel is in the high bits.
        (int Byte, int Shift) Place(int pixel)
        {
            var bit = (long)(pixel % width) * bits;
            return ((pixel / width * rowBytes) + (int)(bit / 8), 8 - bits - (int)(bit % 8));
        }
    }

    // Takes the colour of the neighbour that is nearest to a visible pixel, of the one beside it and the three in the row
    // above, or below.
    private static void Take(byte[] distances, int width, int pixel, int direction, Action<int, int> copy)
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
            copy(from, pixel);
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
