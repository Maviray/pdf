using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// What an image is written as whose file holds it with loss and whose data PDF can't hold: a JPEG, with its alphas as a soft
/// mask without loss (specs WP-03, TF-05).
/// </summary>
internal static class LossyStreams
{
    /// <summary>The quality of the JPEG that an image becomes at its own size.</summary>
    public const int Quality = 90;

    private const int MostOfAJpeg = 65_535;

    /// <summary>Whether a JPEG can be this large.</summary>
    public static bool Fits(int width, int height) => Math.Max(width, height) <= MostOfAJpeg;

    /// <summary>The image that <paramref name="jpeg"/> holds, with its <paramref name="mask"/>, if any, a byte a pixel.</summary>
    public static ImageStreams Of(int width, int height, PdfObject colourSpace, ReadOnlyMemory<byte> jpeg, byte[]? mask) => new(
        new PdfStream(ImageStreams.Dictionary(width, height, colourSpace, 8), jpeg) { EncodedWith = new PdfName("DCTDecode") },
        mask is null ? null : new PdfStream(ImageStreams.Dictionary(width, height, new PdfName("DeviceGray"), 8), mask));

    /// <summary>
    /// The image of <paramref name="colour"/>, 8 bits a sample, which it changes: the colours that nobody sees give way to those
    /// beside them, as the JPEG would mix them into the edge of what is visible.
    /// </summary>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <param name="colourSpace">What the samples stand for.</param>
    /// <param name="colour">The samples: grey, RGB or CMYK, each pixel's together.</param>
    /// <param name="mask">The alphas, a byte a pixel, or null.</param>
    /// <param name="lumaFactors">As <see cref="JpegEncoder"/> takes them.</param>
    /// <param name="quality">The JPEG's quality, 1 to 100.</param>
    public static ImageStreams Of(
        int width, int height, PdfObject colourSpace, byte[] colour, byte[]? mask, (int Horizontal, int Vertical) lumaFactors, int quality)
    {
        var channels = colour.Length / (width * height);
        if (mask is not null)
        {
            HiddenColours.Spread(
                mask, 1, width, (from, to) => colour.AsSpan(channels * from, channels).CopyTo(colour.AsSpan(channels * to)));
        }

        return Of(width, height, colourSpace, JpegEncoder.Encode(colour, width, height, channels, lumaFactors, quality), mask);
    }

    /// <summary>The image scaled down, or null and the <paramref name="problem"/> that keeps it from being scaled, as
    /// <see cref="RasterImage.Downsampled"/> has it.</summary>
    /// <param name="image">The image.</param>
    /// <param name="rows">Gives what its rows are read from. It isn't asked where the image isn't scaled.</param>
    /// <param name="beside">The bytes that those rows hold meanwhile.</param>
    /// <param name="width">The new width, one that <see cref="Fits"/>.</param>
    /// <param name="height">The new height.</param>
    /// <param name="colourSpace">What the samples stand for.</param>
    /// <param name="lumaFactors">As <see cref="JpegEncoder"/> takes them.</param>
    /// <param name="quality">The JPEG's quality, 1 to 100.</param>
    /// <param name="problem">Why it can't be scaled, or null.</param>
    public static ImageStreams? Scaled(
        DecodedImage image,
        Func<SampleRow> rows,
        long beside,
        int width,
        int height,
        PdfObject colourSpace,
        (int Horizontal, int Vertical) lumaFactors,
        int quality,
        out string? problem)
    {
        // What the rows are read from and the scaler's own; and for each new sample itself, the encoder's coefficient and its file
        // twice, and for each alpha itself and the compressed copy (DS-06; P4.12 plan, ruling 6).
        var format = image.Layout.Expanded;
        var (pixels, coded) = ((long)width * height, (long)Whole(width) * Whole(height));
        problem = RasterImage.OverTheLimit(
            beside + AreaScaler.RowBytes(image.PixelWidth, width, format)
            + (format.Channels * ((3 * pixels) + (sizeof(short) * coded))) + (2 * format.MaskBytes * pixels));
        if (problem is not null)
        {
            return null;
        }

        var (colour, mask) = AreaScaler.Scale(rows(), (image.PixelWidth, image.PixelHeight), (width, height), format);
        return Of(width, height, colourSpace, colour, mask, lumaFactors, quality);
    }

    // The side of the whole blocks of 16 that hold it.
    private static int Whole(int side) => (side + 15) / 16 * 16;
}
