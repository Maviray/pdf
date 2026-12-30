using System.Globalization;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// An image that is decoded to be written, because PDF doesn't read its file's data (specs IM-06, IF-02): grey, RGB, CMYK or
/// a palette, with a soft mask when it has transparency. The file is read and checked at the call without its samples being
/// kept, and decoded again here.
/// </summary>
internal abstract class DecodedImage : RasterImage
{
    /// <summary>The most bytes an image's samples and soft mask may take decoded (IM-02, IF-02).</summary>
    internal const long DecodedLimit = 268_435_456;

    /// <param name="digest">The file's SHA-256, in lowercase hex.</param>
    /// <param name="pixelWidth">The width in pixels, as stored.</param>
    /// <param name="pixelHeight">The height in pixels, as stored.</param>
    /// <param name="orientation">The Exif orientation, from 1 to 8.</param>
    /// <param name="horizontalResolution">Pixels per inch along the stored width.</param>
    /// <param name="verticalResolution">Pixels per inch along the stored height.</param>
    /// <param name="profile">The file's colour profile, when it can be used.</param>
    /// <param name="ignoredProfileReason">Why the file's colour profile can't be used, or null.</param>
    protected DecodedImage(
        string digest,
        int pixelWidth,
        int pixelHeight,
        int orientation,
        double horizontalResolution,
        double verticalResolution,
        IccProfile? profile,
        string? ignoredProfileReason)
        : base(digest, pixelWidth, pixelHeight, orientation, horizontalResolution, verticalResolution, profile, ignoredProfileReason)
    {
    }

    /// <summary>How <see cref="Decode"/> gives the samples. It is known without decoding.</summary>
    public abstract SampleLayout Layout { get; }

    public override bool IsCmyk => Layout.Channels == 4;

    public override bool HasSoftMask => Layout.MaskBits > 0;

    /// <summary>Decodes the image whole: its colours, and its mask where <see cref="Layout"/> has one.</summary>
    public abstract (byte[] Colour, byte[]? Mask) Decode();

    /// <summary>Decodes the image, to be scaled.</summary>
    public DecodedSamples Samples()
    {
        var (colour, mask) = Decode();
        return new DecodedSamples(Layout, colour, mask);
    }

    /// <summary>
    /// The decoded samples, with a soft mask when the image has transparency (IM-06). Its colours are in its profile's
    /// <c>ICCBased</c> space when it has one (IC-03); a soft mask's stay grey.
    /// </summary>
    public override ImageStreams AsItIs(PdfReference? profile)
    {
        var (colour, mask) = Decode();
        return Streams((PixelWidth, PixelHeight), ColourSpace(profile), Layout.BitDepth, colour, mask, Layout.MaskBits);
    }

    /// <summary>
    /// The image scaled down (P4 image downsampling spec, DS-05): grey, CMYK or RGB, which a palette image becomes, at 8 or 16
    /// bits, with a soft mask when the image has transparency.
    /// </summary>
    public override ImageStreams? Downsampled(int width, int height, int quality, PdfReference? profile, out string? problem)
    {
        // The stored samples as if all were expanded at once, the scaler's rows, and the new image and its compressed copy
        // (DS-06; P4.8 plan, ruling 6).
        var format = Layout.Expanded;
        problem = OverTheLimit(format.Size(PixelWidth, PixelHeight) + AreaScaler.RowBytes(PixelWidth, width, format) + (2 * format.Size(width, height)));
        if (problem is not null)
        {
            return null;
        }

        var (colour, mask) = AreaScaler.Scale(Samples().CopyRow, (PixelWidth, PixelHeight), (width, height), format);
        return Streams((width, height), Colours(profile), 8 * format.ColourBytes, colour, mask, 8 * format.MaskBytes);
    }

    /// <summary>
    /// Refuses an image of <paramref name="format"/> whose samples and mask take more than <see cref="DecodedLimit"/>. It is
    /// asked before anything is allocated.
    /// </summary>
    /// <exception cref="NotSupportedException"><paramref name="bytes"/> is over the limit.</exception>
    internal static void CheckSize(string format, UInt128 bytes)
    {
        if (bytes > DecodedLimit)
        {
            throw new NotSupportedException(string.Create(
                CultureInfo.InvariantCulture,
                $"The {format} takes {bytes.ToString("N0", CultureInfo.InvariantCulture)} bytes decoded, more than the {DecodedLimit:N0} the library decodes."));
        }
    }

    /// <summary>
    /// The colours of a pixel, grey, RGB or CMYK, or the <c>ICCBased</c> space of a profile, in their place (IC-03); for a palette
    /// image a palette on them, whose string holds the file's colours (IM-06).
    /// </summary>
    protected PdfObject ColourSpace(PdfReference? profile)
    {
        var colours = Colours(profile);
        var palette = Layout.Palette;
        return palette.IsEmpty
            ? colours
            : new PdfArray(new PdfName("Indexed"), colours, new PdfInteger((palette.Length / 3) - 1), new PdfString(palette, PdfStringForm.Hex));
    }

    private PdfObject Colours(PdfReference? profile) => profile is not null
        ? new PdfArray(new PdfName("ICCBased"), profile)
        : new PdfName(Layout.Expanded.Channels switch { 1 => "DeviceGray", 3 => "DeviceRGB", _ => "DeviceCMYK" });

    // The colours' image and, of the same size, its soft mask's.
    private static ImageStreams Streams(
        (int Width, int Height) size, PdfObject colourSpace, int bits, byte[] colour, byte[]? mask, int maskBits)
    {
        PdfStream Image(PdfObject space, int depth, byte[] samples) =>
            new(ImageStreams.Dictionary(size.Width, size.Height, space, depth), samples);

        return new ImageStreams(Image(colourSpace, bits, colour), mask is null ? null : Image(new PdfName("DeviceGray"), maskBits, mask));
    }
}
