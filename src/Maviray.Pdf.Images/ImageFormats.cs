using Maviray.Pdf.Imaging;

namespace Maviray.Pdf;

/// <summary>Adds image formats to the ones that <c>Image</c> takes: GIF and BMP, beside JPEG and PNG.</summary>
public static class ImageFormats
{
    /// <summary>
    /// Lets every document of the process draw GIF and BMP files, with the same <c>Image</c> calls as JPEG and PNG files. Call
    /// it once, when the application starts, before the first document. Calling it again, or from several threads, changes
    /// nothing.
    /// </summary>
    /// <remarks>
    /// <para>A GIF's first frame is drawn, on its canvas, with its transparency.</para>
    /// <para>A BMP is drawn with its transparency where its header describes one, at its own resolution, and with the colour
    /// profile embedded in it.</para>
    /// <para>Both are written without loss, and <see cref="SettingsBuilder.DownsampleImages"/> scales them down as it does a
    /// PNG.</para>
    /// </remarks>
    public static void Register()
    {
        ImageFormat.Gif.Reader = GifImage.Read;
        ImageFormat.Bmp.Reader = BmpImage.Read;
    }
}
