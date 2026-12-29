using Maviray.Pdf.Imaging;

namespace Maviray.Pdf;

/// <summary>Adds image formats to the ones that <c>Image</c> takes: WebP, GIF, BMP and TIFF, beside JPEG and PNG.</summary>
public static class ImageFormats
{
    /// <summary>
    /// Lets every document of the process draw WebP, GIF, BMP and TIFF files, with the same <c>Image</c> calls as JPEG and
    /// PNG files. Call it once, when the application starts, before the first document. Calling it again, or from several
    /// threads, changes nothing.
    /// </summary>
    /// <remarks>
    /// <para>A WebP is drawn with its transparency, at the resolution and the turn that its Exif data give, and with the
    /// colour profile embedded in it. Of an animation, the first frame is drawn, on its canvas. PDF can't hold a lossy
    /// WebP's own data, so it is written as a JPEG of quality 90, or without loss with <see cref="ExactPixels"/> or where a
    /// side is over 65,535 pixels.</para>
    /// <para>A GIF's first frame is drawn, on its canvas, with its transparency.</para>
    /// <para>A BMP is drawn with its transparency where its header describes one, at its own resolution, and with the colour
    /// profile embedded in it.</para>
    /// <para>A TIFF is drawn in black and white, grey, RGB, CMYK or the colours of its palette, at its own depth, resolution
    /// and turn, with its transparency and the colour profile embedded in it. Its data can be without compression, or in LZW,
    /// Deflate or PackBits. A TIFF that holds fax or JPEG data is refused, and so are a BigTIFF, Lab colours, and samples that
    /// aren't whole numbers of 1, 2, 4, 8 or 16 bits.</para>
    /// <para>All others are written without loss. <see cref="SettingsBuilder.DownsampleImages"/> scales a lossy WebP down as
    /// it does a JPEG, and the others as it does a PNG.</para>
    /// </remarks>
    public static void Register()
    {
        ImageFormat.WebP.Reader = WebPImage.Read;
        ImageFormat.Gif.Reader = GifImage.Read;
        ImageFormat.Bmp.Reader = BmpImage.Read;
        ImageFormat.Tiff.Reader = TiffImage.Read;
    }

    /// <summary>
    /// Writes a document's lossy WebP images without loss instead of as JPEGs of quality 90, whose compression adds small
    /// errors to those the file has. That takes several times the space. Off unless set, and the last call counts.
    /// </summary>
    /// <remarks>
    /// <see cref="SettingsBuilder.DownsampleImages"/> then scales them down without loss too. Every other image is written as
    /// it is without this.
    /// </remarks>
    /// <param name="settings">The document's settings.</param>
    /// <param name="value">True to turn it on, false to turn it off again.</param>
    /// <exception cref="ArgumentNullException"><paramref name="settings"/> is null.</exception>
    public static SettingsBuilder ExactPixels(this SettingsBuilder settings, bool value = true)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.UsesExactPixels = value;
        return settings;
    }
}
