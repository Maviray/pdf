using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Writer;

/// <summary>How a document scales down the images that have more pixels than their draws need (spec DS-01 to DS-07).</summary>
/// <param name="Resolution">The pixels per inch that an image is scaled down to: a finite number above 0.</param>
/// <param name="Quality">The quality that a scaled JPEG is written with, from 1 to 100.</param>
/// <param name="NotDownsampled">Called when the document closes, once for each image that should be scaled down and is
/// written as it is, with why.</param>
internal sealed record ImageDownsampling(double Resolution, int Quality, Action<RasterImage, string> NotDownsampled)
{
    // An image is scaled only where a draw shows more than this many times the resolution (DS-01).
    private const decimal Threshold = 1.5m;

    /// <summary>
    /// The pixels that a draw needs of <paramref name="image"/> along its stored width and height, which cover
    /// <paramref name="area"/> on the page, in points: never more than the image has, and at least 1 (DS-01). They are all of
    /// its pixels unless it has more than one and a half times what the resolution asks for along an axis.
    /// </summary>
    public (int Width, int Height) PixelsFor(RasterImage image, (double Width, double Height) area)
    {
        ArgumentNullException.ThrowIfNull(image);
        var (width, height) = (area.Width / 72 * Resolution, area.Height / 72 * Resolution);

        // The ratio is rounded, not the pixels compared with a rounded need: at exactly one and a half times, neither the need
        // nor the ratio is exact in binary (P4.8 plan, ruling 2).
        return Rounded(Math.Max(image.PixelWidth / width, image.PixelHeight / height)) > Threshold
            ? (Needed(width, image.PixelWidth), Needed(height, image.PixelHeight))
            : (image.PixelWidth, image.PixelHeight);
    }

    private static int Needed(double need, int pixels) => (int)Math.Clamp(decimal.Ceiling(Rounded(need)), 1, pixels);

    // As D-03 rounds what is written: to 15 significant digits, which the conversion does, and then to four decimals, a half
    // away from zero. So a turn's error in the last bit doesn't count, and every platform finds the same size. No image has as
    // many pixels as the largest integer.
    private static decimal Rounded(double value) => decimal.Round((decimal)Math.Min(value, int.MaxValue), 4, MidpointRounding.AwayFromZero);
}
