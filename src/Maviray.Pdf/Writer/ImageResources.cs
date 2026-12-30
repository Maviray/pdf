using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using Maviray.Pdf.Drawing;
using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Writer;

/// <summary>
/// The images of one document (spec IM-07). An image gets its resource name (<c>/Im1</c>, <c>/Im2</c>, …) and its object
/// the first time a page draws it, and is written then, so the writer keeps only its reference. Images are told apart by
/// their files' digests, so one file is one XObject however many calls, pages and fits draw it. Their colour profiles are
/// told apart by their digests too, so images with one profile share its stream (IC-03). A shadow's image is told apart
/// by its mask's pixels and its colour, and its mask by its pixels, so equal shadows share both (spec DC-02).
/// <para>
/// In a document that scales images down, each is written by <see cref="WriteAll"/> instead, at the largest size that its
/// draws need, once all of them are known (P4 image downsampling spec, DS-02).
/// </para>
/// </summary>
internal sealed class ImageResources
{
    private readonly PdfFileWriter _file;
    private readonly ImageDownsampling? _downsampling;
    private readonly bool _exactPixels;
    private readonly Dictionary<string, (PdfName Name, PdfReference Reference)> _images = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PdfReference> _profiles = new(StringComparer.Ordinal);
    private readonly Dictionary<(ShadowMask Mask, DeviceColor Color), (PdfName Name, PdfReference Reference)> _shadows = [];
    private readonly Dictionary<ShadowMask, (string Digest, PdfReference Reference)> _masks = [];
    private readonly Dictionary<string, PdfReference> _maskObjects = new(StringComparer.Ordinal);

    // The images to write when the document closes, in the order they were first drawn, and by digest.
    private readonly List<DrawnImage> _drawn = [];
    private readonly Dictionary<string, DrawnImage> _drawnByDigest = new(StringComparer.Ordinal);

    /// <param name="file">The document's file.</param>
    /// <param name="downsampling">How its images are scaled down, or null to write each as it is on its first use.</param>
    /// <param name="exactPixels">Whether none is compressed again as a JPEG (P4 image formats spec, IF-04).</param>
    public ImageResources(PdfFileWriter file, ImageDownsampling? downsampling = null, bool exactPixels = false)
    {
        ArgumentNullException.ThrowIfNull(file);
        _file = file;
        _downsampling = downsampling;
        _exactPixels = exactPixels;
    }

    /// <summary>
    /// The name and object of <paramref name="image"/>'s XObject, which is written on its first use, or by
    /// <see cref="WriteAll"/> in a document that scales images down.
    /// </summary>
    /// <param name="image">The image that is drawn.</param>
    /// <param name="area">The points that its stored width and height cover on the page. Without them the draw needs all its
    /// pixels.</param>
    public (PdfName Name, PdfReference Reference) Use(RasterImage image, (double Width, double Height)? area = null)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (_exactPixels)
        {
            image = image.WithExactPixels;
        }

        if (!_images.TryGetValue(image.Digest, out var entry))
        {
            entry = (new PdfName(string.Create(CultureInfo.InvariantCulture, $"Im{_images.Count + 1}")), _file.Reserve());
            _images.Add(image.Digest, entry);
            if (_downsampling is null)
            {
                image.Write(_file, entry.Reference, ProfileOf(image));
            }
        }

        if (_downsampling is not null)
        {
            var needed = area is { } points ? _downsampling.PixelsFor(image, points) : (image.PixelWidth, image.PixelHeight);
            if (!_drawnByDigest.TryGetValue(image.Digest, out var drawn))
            {
                drawn = new DrawnImage(image, entry.Reference);
                _drawnByDigest.Add(image.Digest, drawn);
                _drawn.Add(drawn);
            }

            drawn.Need(needed);
        }

        return entry;
    }

    /// <summary>
    /// Writes the images of a document that scales them down, in the order they were first drawn, holding the samples of one
    /// at a time (DS-02 and DS-06). A document that doesn't has none left to write.
    /// </summary>
    public void WriteAll()
    {
        foreach (var drawn in _drawn)
        {
            Write(drawn.Image, drawn.Reference, drawn.Pixels);
        }
    }

    // Scaled down where no draw needs all the pixels, unless that takes as many bytes or more, or can't be done (DS-02, DS-07).
    private void Write(RasterImage image, PdfReference reference, (int Width, int Height) pixels)
    {
        var profile = ProfileOf(image);
        if (pixels == (image.PixelWidth, image.PixelHeight))
        {
            image.Write(_file, reference, profile);
            return;
        }

        var scaled = image.Downsampled(pixels.Width, pixels.Height, _downsampling!.Quality, profile, out var problem)?.Encoded(_file);
        if (scaled is null)
        {
            _downsampling.NotDownsampled(image, problem!);
            image.Write(_file, reference, profile);
            return;
        }

        // The image as it is may have to be decoded again, and its compressed copy is held only while it isn't longer. So
        // comparing takes no more than scaling did (DS-06), except where a JPEG of all its pixels is made whole: for a lossy
        // WebP, and for a TIFF's JPEG page that is decoded.
        (image.AsItIs(profile).Encoded(_file, scaled.Length) ?? scaled).Write(_file, reference);
    }

    private PdfReference? ProfileOf(RasterImage image) => image.Profile is { } profile ? UseProfile(profile) : null;

    /// <summary>
    /// The object of <paramref name="profile"/>'s <c>ICCBased</c> stream, written the first time its digest is seen
    /// (IC-03): its number of components, the device colour space a reader falls back on, and its bytes, compressed at
    /// the document's level.
    /// </summary>
    public PdfReference UseProfile(IccProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (!_profiles.TryGetValue(profile.Digest, out var reference))
        {
            reference = _file.Reserve();
            _profiles.Add(profile.Digest, reference);
            var alternate = profile.Components switch { 1 => "DeviceGray", 3 => "DeviceRGB", _ => "DeviceCMYK" };
            _file.Write(reference, new PdfStream(
                new PdfDictionary()
                    .Set(new PdfName("N"), new PdfInteger(profile.Components))
                    .Set(new PdfName("Alternate"), new PdfName(alternate)),
                profile.Bytes));
        }

        return reference;
    }

    /// <summary>
    /// The name and object of the image of a shadow of <paramref name="color"/> through <paramref name="mask"/>, which is
    /// written on its first use (P3.19 plan, ruling 12). The image is one bit a pixel, all of the one colour of an
    /// indexed space, and the mask's pixels are its soft mask. A CMYK colour's space has the base <c>/DeviceCMYK</c>, and
    /// four bytes, each its value times 255 divided by 100, a half rounded away from zero (spec CM-02).
    /// </summary>
    public (PdfName Name, PdfReference Reference) UseShadow(ShadowMask mask, DeviceColor color)
    {
        ArgumentNullException.ThrowIfNull(mask);
        if (_shadows.TryGetValue((mask, color), out var entry))
        {
            return entry;
        }

        var (digest, maskReference) = UseMask(mask);
        var (space, components, kind) = color.Cmyk is { } ink
            ? ("DeviceCMYK", (byte[])[Percent(ink.Cyan), Percent(ink.Magenta), Percent(ink.Yellow), Percent(ink.Black)], "cmyk ")
            : ("DeviceRGB", [Byte(color.Rgb.Red), Byte(color.Rgb.Green), Byte(color.Rgb.Blue)], "");
        var key = $"shadow {digest} {kind}{Convert.ToHexStringLower(components)}";
        if (!_images.TryGetValue(key, out entry))
        {
            entry = (new PdfName(string.Create(CultureInfo.InvariantCulture, $"Im{_images.Count + 1}")), _file.Reserve());
            _images.Add(key, entry);
            var colourSpace = new PdfArray(new PdfName("Indexed"), new PdfName(space), new PdfInteger(0), new PdfString(components, PdfStringForm.Hex));
            _file.Write(entry.Reference, new PdfStream(
                ImageStreams.Dictionary(mask.PixelWidth, mask.PixelHeight, colourSpace, bits: 1).Set(new PdfName("SMask"), maskReference),
                new byte[(mask.PixelWidth + 7) / 8 * mask.PixelHeight]));
        }

        _shadows.Add((mask, color), entry);
        return entry;
    }

    /// <summary>
    /// The digest of <paramref name="mask"/>'s pixels, and the object of the greyscale image that holds them, written the
    /// first time those pixels are seen. The digest is the SHA-256 of the width and height in pixels, four bytes each,
    /// big-endian, then the pixels, in lowercase hex.
    /// </summary>
    private (string Digest, PdfReference Reference) UseMask(ShadowMask mask)
    {
        if (_masks.TryGetValue(mask, out var known))
        {
            return known;
        }

        var pixels = mask.Pixels();
        Span<byte> size = stackalloc byte[8];
        BinaryPrimitives.WriteInt32BigEndian(size, mask.PixelWidth);
        BinaryPrimitives.WriteInt32BigEndian(size[4..], mask.PixelHeight);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(size);
        hash.AppendData(pixels);
        var digest = Convert.ToHexStringLower(hash.GetHashAndReset());
        if (!_maskObjects.TryGetValue(digest, out var reference))
        {
            reference = _file.Reserve();
            _maskObjects.Add(digest, reference);
            _file.Write(reference, new PdfStream(ImageStreams.Dictionary(mask.PixelWidth, mask.PixelHeight, new PdfName("DeviceGray"), bits: 8), pixels));
        }

        _masks.Add(mask, (digest, reference));
        return (digest, reference);
    }

    private static byte Byte(double component) => (byte)Math.Round(component * 255);

    private static byte Percent(double value) => (byte)Math.Round(value * 255 / 100, MidpointRounding.AwayFromZero);

    /// <summary>An image to write when the document closes, with the most pixels along each axis that a draw needs.</summary>
    private sealed class DrawnImage(RasterImage image, PdfReference reference)
    {
        public RasterImage Image { get; } = image;

        public PdfReference Reference { get; } = reference;

        public (int Width, int Height) Pixels { get; private set; }

        public void Need((int Width, int Height) pixels) =>
            Pixels = (Math.Max(Pixels.Width, pixels.Width), Math.Max(Pixels.Height, pixels.Height));
    }
}
