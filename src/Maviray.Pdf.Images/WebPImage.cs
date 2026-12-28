using System.Security.Cryptography;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// A WebP file with lossless image data, or an animation whose first frame is lossless, read at the call (specs WP-01 and
/// WP-02): its chunks are walked and its pixels decoded, without being kept. It is written as RGB at 8 bits, with a soft mask
/// when a pixel isn't opaque or the frame doesn't cover its canvas. The pixels decide that, not the file's flags.
/// </summary>
internal sealed class WebPImage : DecodedImage
{
    private const double DefaultResolution = 96;

    private readonly WebPFile _file;

    private WebPImage(string digest, WebPFile file, SampleLayout layout)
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
        _file = file;
        Layout = layout;
    }

    public override string Format => "WebP";

    public override SampleLayout Layout { get; }

    /// <summary>Reads <paramref name="file"/>, which must start with WebP's signature.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="file"/> is null.</exception>
    /// <exception cref="NotSupportedException">The file is of a kind the library doesn't read, or takes more than 256 MiB
    /// decoded.</exception>
    /// <exception cref="InvalidDataException">The file is damaged.</exception>
    public static new WebPImage Read(byte[] file)
    {
        var webP = WebPFile.Read(file);
        if (webP.Image.IsLossy)
        {
            throw new NotSupportedException("The WebP holds lossy image data, which the library doesn't read.");
        }

        var (image, opaque) = (webP.Image, new SampleLayout(webP.Width, webP.Height, 3, 8, 0, default));
        var masked = opaque with { MaskBits = 8 };
        var covered = (image.Width, image.Height) == (webP.Width, webP.Height);
        CheckSize("WebP", (covered && !image.HasAlpha ? opaque : masked).Size);

        // Some files have transparency and don't say so.
        var layout = IsOpaque(webP) && covered ? opaque : masked;
        CheckSize("WebP", layout.Size);
        return new WebPImage(Convert.ToHexStringLower(SHA256.HashData(file)), webP, layout);
    }

    /// <summary>The canvas's colours and alphas: black at alpha 0 where the frame doesn't cover it.</summary>
    public override (byte[] Colour, byte[]? Mask) Decode()
    {
        var colour = new byte[3 * PixelWidth * PixelHeight];
        var mask = HasSoftMask ? new byte[PixelWidth * PixelHeight] : null;
        var decoder = DecoderOf(_file);
        var row = new uint[_file.Image.Width];
        for (var y = 0; y < _file.Image.Height; y++)
        {
            decoder.ReadRow(row);
            var start = ((_file.Y + y) * PixelWidth) + _file.X;
            var colours = colour.AsSpan(3 * start, 3 * row.Length);
            for (var x = 0; x < row.Length; x++)
            {
                var pixel = row[x];
                colours[3 * x] = (byte)(pixel >> 16);
                colours[(3 * x) + 1] = (byte)(pixel >> 8);
                colours[(3 * x) + 2] = (byte)pixel;
            }

            if (mask is not null)
            {
                var alphas = mask.AsSpan(start, row.Length);
                for (var x = 0; x < row.Length; x++)
                {
                    alphas[x] = (byte)(row[x] >> 24);
                }
            }
        }

        return (colour, mask);
    }

    // Decodes every pixel, a row at a time, and tells whether all are opaque.
    private static bool IsOpaque(WebPFile file)
    {
        var decoder = DecoderOf(file);
        var row = new uint[file.Image.Width];
        var all = uint.MaxValue;
        for (var y = 0; y < file.Image.Height; y++)
        {
            decoder.ReadRow(row);
            foreach (var pixel in row)
            {
                all &= pixel;
            }
        }

        return all >> 24 == byte.MaxValue;
    }

    private static Vp8lDecoder DecoderOf(WebPFile file) => new(file.Image.Data, file.Image.Width, file.Image.Height);
}
