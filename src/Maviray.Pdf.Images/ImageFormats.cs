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
    /// Deflate, PackBits, fax (Group 3 and Group 4) or JPEG. Fax data goes into the PDF as it is where every viewer shows it
    /// right, and is coded again in Group 4 where not. JPEG data goes in as it is where the page has it in one part, or in
    /// strips that can follow one another. Any other page of it, such as one in tiles or with transparency, is written as a
    /// JPEG of quality 90, or without loss with <see cref="ExactPixels"/> or where a side is over 65,535 pixels. These are
    /// refused:</para>
    /// <list type="bullet">
    /// <item><description>a BigTIFF;</description></item>
    /// <item><description>the JPEG data of TIFF 6.0 itself (compression 6), JPEG data that is lossless, arithmetic-coded or of
    /// 12 bits, fax data in the uncompressed mode, LZW as it was before TIFF 6.0, and every other compression;</description></item>
    /// <item><description>a JPEG of two channels or of more than four, such as grey or CMYK with an alpha beside it, unless each
    /// channel is stored by itself;</description></item>
    /// <item><description>YCbCr that isn't JPEG data or has other channels beside it, Lab and every other kind of colour, and
    /// inks other than CMYK;</description></item>
    /// <item><description>samples that aren't unsigned integers of 1, 2, 4, 8 or 16 bits, RGB and CMYK with fewer than 8 bits a
    /// channel, a palette of 16 bits or in JPEG data, and channels of different depths;</description></item>
    /// <item><description>a palette whose colours are multiplied by an alpha;</description></item>
    /// <item><description>a predictor other than the horizontal one of 8 or 16 bits, and bits in the order of fax
    /// (<c>FillOrder</c> 2) in anything but fax data.</description></item>
    /// </list>
    /// <para>All others are written without loss. <see cref="SettingsBuilder.DownsampleImages"/> scales a lossy WebP and a
    /// TIFF's page of JPEG data down as it does a JPEG, and the others as it does a PNG.</para>
    /// </remarks>
    public static void Register()
    {
        ImageFormat.WebP.Reader = WebPImage.Read;
        ImageFormat.Gif.Reader = GifImage.Read;
        ImageFormat.Bmp.Reader = BmpImage.Read;
        ImageFormat.Tiff.Reader = TiffImage.Read;
    }

    /// <summary>
    /// Writes a document's lossy WebP images, and the TIFF pages whose JPEG data can't go into the PDF as it is, without loss
    /// instead of as JPEGs of quality 90, whose compression adds small errors to those the file has. That takes several times
    /// the space. Off unless set, and the last call counts.
    /// </summary>
    /// <remarks>
    /// <see cref="SettingsBuilder.DownsampleImages"/> then scales them down without loss too. Every other image is written, and
    /// scaled down, as it is without this.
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
