using Maviray.Pdf.Imaging;

namespace Maviray.Pdf;

/// <summary>Adds image formats to the ones that <c>Image</c> takes: WebP, GIF and BMP, beside JPEG and PNG.</summary>
public static class ImageFormats
{
    /// <summary>
    /// Lets every document of the process draw WebP, GIF and BMP files, with the same <c>Image</c> calls as JPEG and PNG
    /// files. Call it once, when the application starts, before the first document. Calling it again, or from several
    /// threads, changes nothing.
    /// </summary>
    /// <remarks>
    /// <para>A WebP is drawn with its transparency, at the resolution and the turn that its Exif data give, and with the
    /// colour profile embedded in it. Of an animation, the first frame is drawn, on its canvas. PDF can't hold a lossy
    /// WebP's own data, so it is written as a JPEG of quality 90, or without loss where a side is over 65,535 pixels.</para>
    /// <para>A GIF's first frame is drawn, on its canvas, with its transparency.</para>
    /// <para>A BMP is drawn with its transparency where its header describes one, at its own resolution, and with the colour
    /// profile embedded in it.</para>
    /// <para>All others are written without loss. <see cref="SettingsBuilder.DownsampleImages"/> scales a lossy WebP down as
    /// it does a JPEG, and the others as it does a PNG.</para>
    /// </remarks>
    public static void Register()
    {
        ImageFormat.WebP.Reader = WebPImage.Read;
        ImageFormat.Gif.Reader = GifImage.Read;
        ImageFormat.Bmp.Reader = BmpImage.Read;
    }
}
