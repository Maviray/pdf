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
/// </summary>
internal sealed class ImageResources
{
    private readonly PdfFileWriter _file;
    private readonly Dictionary<string, (PdfName Name, PdfReference Reference)> _images = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PdfReference> _profiles = new(StringComparer.Ordinal);
    private readonly Dictionary<(ShadowMask Mask, DeviceColor Color), (PdfName Name, PdfReference Reference)> _shadows = [];
    private readonly Dictionary<ShadowMask, (string Digest, PdfReference Reference)> _masks = [];
    private readonly Dictionary<string, PdfReference> _maskObjects = new(StringComparer.Ordinal);

    public ImageResources(PdfFileWriter file)
    {
        ArgumentNullException.ThrowIfNull(file);
        _file = file;
    }

    /// <summary>The name and object of <paramref name="image"/>'s XObject, which is written on its first use.</summary>
    public (PdfName Name, PdfReference Reference) Use(RasterImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (!_images.TryGetValue(image.Digest, out var entry))
        {
            entry = (new PdfName(string.Create(CultureInfo.InvariantCulture, $"Im{_images.Count + 1}")), _file.Reserve());
            _images.Add(image.Digest, entry);
            image.Write(_file, entry.Reference, image.Profile is { } profile ? UseProfile(profile) : null);
        }

        return entry;
    }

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
                Image(mask.PixelWidth, mask.PixelHeight, colourSpace, bits: 1).Set(new PdfName("SMask"), maskReference),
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
            _file.Write(reference, new PdfStream(Image(mask.PixelWidth, mask.PixelHeight, new PdfName("DeviceGray"), bits: 8), pixels));
        }

        _masks.Add(mask, (digest, reference));
        return (digest, reference);
    }

    private static PdfDictionary Image(int width, int height, PdfObject colourSpace, int bits) =>
        new PdfDictionary()
            .Set(PdfName.Type, new PdfName("XObject"))
            .Set(PdfName.Subtype, new PdfName("Image"))
            .Set(new PdfName("Width"), new PdfInteger(width))
            .Set(new PdfName("Height"), new PdfInteger(height))
            .Set(new PdfName("ColorSpace"), colourSpace)
            .Set(new PdfName("BitsPerComponent"), new PdfInteger(bits));

    private static byte Byte(double component) => (byte)Math.Round(component * 255);

    private static byte Percent(double value) => (byte)Math.Round(value * 255 / 100, MidpointRounding.AwayFromZero);
}
