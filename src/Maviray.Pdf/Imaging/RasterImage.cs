using System.Globalization;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// An image file the call read (spec IM-02): its size and orientation, its resolution, and the digest that tells it
/// apart from other files (IM-07). Each format writes its own image XObject.
/// </summary>
internal abstract class RasterImage
{
    /// <summary>The message for a file of no known format while no <see cref="ImageFormat"/> has a reader.</summary>
    internal const string NeitherJpegNorPng = "The image is neither a JPEG nor a PNG file.";

    // The most bytes that decoding an image and scaling it may hold at once (spec DS-06): 256 MiB, the limit at which a PNG
    // is refused when read.
    private const long MemoryLimit = 268_435_456;

    private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    // A start of image marker, and the start of the marker that follows it.
    private static ReadOnlySpan<byte> JpegSignature => [0xFF, 0xD8, 0xFF];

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

    /// <summary>The file's format, as messages name it: <c>JPEG</c>, <c>PNG</c> or an <see cref="ImageFormat"/>'s name.</summary>
    public abstract string Format { get; }

    /// <summary>The pages of its file that <c>Image</c> doesn't draw, because it draws the first (spec TF-01), or 0.</summary>
    public virtual int PagesLeftOut => 0;

    /// <summary>
    /// The SHA-256 of its whole file, in lowercase hex, where it has <see cref="PagesLeftOut"/>. Two files can have the same
    /// first page, and so the same <see cref="Digest"/>, and each has pages of its own that are left out.
    /// </summary>
    public virtual string FileDigest => Digest;

    /// <summary>Whether its colours are CMYK, which PDF/A refuses unless it has a usable colour profile (IM-08, IC-04).</summary>
    public virtual bool IsCmyk => false;

    /// <summary>Whether it is written with a soft mask, so a page that draws it needs a transparency group (IM-07).</summary>
    public virtual bool HasSoftMask => false;

    /// <summary>
    /// The image as a document writes it that asks for exact pixels (IF-04): the same, unless it would be decoded and
    /// compressed again as a JPEG.
    /// </summary>
    public virtual RasterImage WithExactPixels => this;

    /// <summary>
    /// Reads <paramref name="file"/>, recognised by its signature: a JPEG or a PNG, or an <see cref="ImageFormat"/> that has a
    /// reader (spec IF-01).
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="file"/> is null.</exception>
    /// <exception cref="NotSupportedException">The file is of no format that is read, or a kind of it that isn't.</exception>
    /// <exception cref="InvalidDataException">The file is damaged.</exception>
    public static RasterImage Read(byte[] file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (file.AsSpan().StartsWith(PngSignature))
        {
            return PngImage.Read(file);
        }

        if (file.AsSpan().StartsWith(JpegSignature))
        {
            return JpegImage.Read(file);
        }

        return ImageFormat.Of(file) is { } format ? format.Read(file) : throw ImageFormat.Unknown();
    }

    /// <summary>
    /// The problem of an image that would take <paramref name="bytes"/> to decode and scale, or null where DS-06's limit lets
    /// it. It is asked before anything is allocated.
    /// </summary>
    internal static string? OverTheLimit(long bytes) => bytes <= MemoryLimit
        ? null
        : string.Create(CultureInfo.InvariantCulture, $"it would take {bytes:N0} bytes to decode and scale, more than the {MemoryLimit:N0} the library allows");

    /// <summary>
    /// Writes the image's XObject under <paramref name="reference"/>, and any object it needs, with its colours in the
    /// <c>ICCBased</c> space of <paramref name="profile"/> when it is given (IC-03).
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="file"/> or <paramref name="reference"/> is null.</exception>
    public void Write(PdfFileWriter file, PdfReference reference, PdfReference? profile) => AsItIs(profile).Write(file, reference);

    /// <summary>
    /// The image as its file gives it, with its colours in the <c>ICCBased</c> space of <paramref name="profile"/> when it is
    /// given (IC-03).
    /// </summary>
    public abstract ImageStreams AsItIs(PdfReference? profile);

    /// <summary>
    /// The image scaled down (spec DS-03 to DS-05), or null and the <paramref name="problem"/> that keeps it from being
    /// scaled: a phrase about the image, as DS-07's message gives it.
    /// </summary>
    /// <param name="width">Its new width in pixels, at least 1, and at most <see cref="PixelWidth"/>.</param>
    /// <param name="height">Its new height in pixels, at least 1, and at most <see cref="PixelHeight"/>.</param>
    /// <param name="quality">The quality a JPEG is written with, 1 to 100. Any other image is written without loss.</param>
    /// <param name="profile">The object of its colour profile, as for <see cref="AsItIs"/>.</param>
    /// <param name="problem">Why it can't be scaled, or null.</param>
    public abstract ImageStreams? Downsampled(int width, int height, int quality, PdfReference? profile, out string? problem);
}
