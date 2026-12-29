using System.Security.Cryptography;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// A WebP file, read at the call (specs WP-01 to WP-03): its chunks are walked and its image is checked, without its pixels
/// being kept. It has a soft mask when a pixel isn't opaque or the image doesn't cover its canvas, as an animation's first
/// frame may not. The pixels decide that, not the file's flags.
/// </summary>
internal abstract class WebPImage : DecodedImage
{
    private const double DefaultResolution = 96;

    protected WebPImage(string digest, WebPFile file, SampleLayout layout)
        : base(
            digest,
            file.Width,
            file.Height,
            file.Exif.Orientation,
            file.Exif.HorizontalResolution ?? DefaultResolution,
            file.Exif.VerticalResolution ?? DefaultResolution,
            file.Profile,
            file.IgnoredProfileReason)
    {
        File = file;
        Layout = layout;
    }

    public override string Format => "WebP";

    public override SampleLayout Layout { get; }

    protected WebPFile File { get; }

    /// <summary>Reads <paramref name="file"/>, which must start with WebP's signature.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="file"/> is null.</exception>
    /// <exception cref="NotSupportedException">The file is of a kind the library doesn't read, or takes more than 256 MiB
    /// decoded.</exception>
    /// <exception cref="InvalidDataException">The file is damaged.</exception>
    public static new WebPImage Read(byte[] file)
    {
        var webP = WebPFile.Read(file);
        var (image, opaque) = (webP.Image, new SampleLayout(webP.Width, webP.Height, 3, 8, 0, default));
        var masked = opaque with { MaskBits = 8 };
        var covered = (image.Width, image.Height) == (webP.Width, webP.Height);
        CheckSize("WebP", (covered && !image.HasAlpha ? opaque : masked).Size);

        // Some files have transparency and don't say so.
        var isOpaque = image.IsLossy ? LossyWebPImage.IsOpaque(webP) : LosslessWebPImage.IsOpaque(webP);
        var layout = isOpaque && covered ? opaque : masked;
        CheckSize("WebP", layout.Size);
        var digest = Convert.ToHexStringLower(SHA256.HashData(file));
        return image.IsLossy ? new LossyWebPImage(digest, webP, layout) : new LosslessWebPImage(digest, webP, layout);
    }
}
