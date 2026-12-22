using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// An image file the call read (spec IM-02): its size and orientation, its resolution, and the digest that tells it
/// apart from other files (IM-07). Each format writes its own image XObject.
/// </summary>
internal abstract class RasterImage
{
    /// <summary>The message for a file that is neither format.</summary>
    internal const string NeitherJpegNorPng = "The image is neither a JPEG nor a PNG file.";

    private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <param name="digest">The file's SHA-256, in lowercase hex.</param>
    /// <param name="pixelWidth">The width in pixels, as stored.</param>
    /// <param name="pixelHeight">The height in pixels, as stored.</param>
    /// <param name="orientation">The Exif orientation, from 1 to 8.</param>
    /// <param name="horizontalResolution">Pixels per inch along the stored width.</param>
    /// <param name="verticalResolution">Pixels per inch along the stored height.</param>
    /// <param name="profile">The file's colour profile, when it can be used.</param>
    /// <param name="ignoredProfileReason">Why the file's colour profile can't be used, or null.</param>
    protected RasterImage(
        string digest,
        int pixelWidth,
        int pixelHeight,
        int orientation,
        double horizontalResolution,
        double verticalResolution,
        IccProfile? profile,
        string? ignoredProfileReason)
    {
        Digest = digest;
        PixelWidth = pixelWidth;
        PixelHeight = pixelHeight;
        Orientation = orientation;
        HorizontalResolution = horizontalResolution;
        VerticalResolution = verticalResolution;
        Profile = profile;
        IgnoredProfileReason = ignoredProfileReason;
    }

    /// <summary>The file's SHA-256, in lowercase hex. Files with the same bytes are one image in a document (IM-07).</summary>
    public string Digest { get; }

    /// <summary>The width in pixels, as stored.</summary>
    public int PixelWidth { get; }

    /// <summary>The height in pixels, as stored.</summary>
    public int PixelHeight { get; }

    /// <summary>The Exif orientation, from 1 to 8: how the stored pixels turn to be seen (IM-05).</summary>
    public int Orientation { get; }

    /// <summary>Pixels per inch along the stored width: the file's own, or 96 (IM-03).</summary>
    public double HorizontalResolution { get; }

    /// <summary>Pixels per inch along the stored height: the file's own, or 96 (IM-03).</summary>
    public double VerticalResolution { get; }

    /// <summary>The colour profile the file carries, when it can be used (spec IC-01, IC-02), or null.</summary>
    public IccProfile? Profile { get; }

    /// <summary>
    /// Why a colour profile the file carries is ignored, or null when none is (IC-05). A PNG with a second <c>iCCP</c>
    /// chunk has both: its first chunk's <see cref="Profile"/>, and the second's reason.
    /// </summary>
    public string? IgnoredProfileReason { get; }

    /// <summary>The file's format, as messages name it: <c>JPEG</c> or <c>PNG</c>.</summary>
    public abstract string Format { get; }

    /// <summary>Whether its colours are CMYK, which PDF/A refuses unless it has a usable colour profile (IM-08, IC-04).</summary>
    public virtual bool IsCmyk => false;

    /// <summary>Whether it is written with a soft mask, so a page that draws it needs a transparency group (IM-07).</summary>
    public virtual bool HasSoftMask => false;

    /// <summary>Reads <paramref name="file"/>, a JPEG or a PNG, recognised by its signature.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="file"/> is null.</exception>
    /// <exception cref="NotSupportedException">The file is neither format, or a kind of it that PDF can't hold.</exception>
    /// <exception cref="InvalidDataException">The file is damaged.</exception>
    public static RasterImage Read(byte[] file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return file.AsSpan().StartsWith(PngSignature) ? PngImage.Read(file) : JpegImage.Read(file);
    }

    /// <summary>
    /// Writes the image's XObject under <paramref name="reference"/>, and any object it needs, with its colours in the
    /// <c>ICCBased</c> space of <paramref name="profile"/> when it is given (IC-03).
    /// </summary>
    public abstract void Write(PdfFileWriter file, PdfReference reference, PdfReference? profile);
}
