using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// A lossy WebP, or an animation whose first frame is lossy (spec WP-03). It is written as a JPEG of quality 90 from its own
/// luma and chroma, with its alphas as a soft mask without loss. In a document that asks for exact pixels, or where no JPEG
/// can be as large, it is written as RGB (IF-04).
/// </summary>
internal sealed class LossyWebPImage(string digest, WebPFile file, SampleLayout layout, bool isExact = false)
    : WebPImage(digest, file, layout)
{
    private const int Quality = 90;
    private const int MostOfAJpeg = 65_535;

    public override RasterImage WithExactPixels => new LossyWebPImage(Digest, File, Layout, isExact: true);

    /// <summary>The canvas's colours and alphas.</summary>
    public override (byte[] Colour, byte[]? Mask) Decode()
    {
        var rows = new LossyRows(File);
        var stride = 3 * PixelWidth;
        var colour = new byte[stride * PixelHeight];
        for (var y = 0; y < PixelHeight; y++)
        {
            rows.CopyRgb(y, colour.AsSpan(y * stride, stride));
        }

        return (colour, Mask(rows));
    }

    public override ImageStreams AsItIs(PdfReference? profile)
    {
        if (!IsWrittenAsAJpeg(PixelWidth, PixelHeight))
        {
            return base.AsItIs(profile);
        }

        var rows = new LossyRows(File);
        var jpeg = JpegEncoder.Encode(rows.CopyPlane, PixelWidth, PixelHeight, Quality);
        return Streams(PixelWidth, PixelHeight, profile, jpeg, Mask(rows));
    }

    public override ImageStreams? Downsampled(int width, int height, int quality, PdfReference? profile, out string? problem)
    {
        if (!IsWrittenAsAJpeg(width, height))
        {
            return base.Downsampled(width, height, quality, profile, out problem);
        }

        // The scaler's rows, and for each new pixel its RGB and the encoder's coefficients and file, and its alpha and the
        // compressed copy of that (DS-06; P4.12 plan, ruling 6). The image itself is decoded a few rows at a time.
        var format = new SampleFormat(3, 1, HasSoftMask ? 1 : 0);
        var (pixels, coded) = ((long)width * height, (long)Whole(width) * Whole(height));
        problem = OverTheLimit(AreaScaler.RowBytes(PixelWidth, width, format) + (9 * pixels) + (6 * coded) + (HasSoftMask ? 2 * pixels : 0));
        if (problem is not null)
        {
            return null;
        }

        var (colour, mask) = AreaScaler.Scale(SampleRows(), (PixelWidth, PixelHeight), (width, height), format);
        if (mask is not null)
        {
            // The scaler leaves the hidden colours as they were, and the JPEG would mix them into the edge of what is visible.
            HiddenColours.Spread(mask, 1, width, (from, to) => colour.AsSpan(3 * from, 3).CopyTo(colour.AsSpan(3 * to)));
        }

        return Streams(width, height, profile, JpegEncoder.Encode(colour, width, height, 3, (2, 2), quality), mask);
    }

    /// <summary>
    /// Decodes <paramref name="file"/>'s modes and coefficients, which are all that can be damaged in a picture, and every alpha,
    /// and tells whether all are opaque.
    /// </summary>
    /// <exception cref="InvalidDataException">The image is damaged.</exception>
    public static bool IsOpaque(WebPFile file)
    {
        var image = file.Image;
        Vp8Decoder.Check(image.Data);
        if (!image.HasAlpha)
        {
            return true;
        }

        var alpha = new WebPAlpha(image.Alpha, image.Width, image.Height);
        var row = new byte[image.Width];
        var isOpaque = true;
        for (var y = 0; y < image.Height; y++)
        {
            alpha.ReadRow(row);
            isOpaque &= !row.AsSpan().ContainsAnyExcept(byte.MaxValue);
        }

        return isOpaque;
    }

    // The side of the whole blocks of 16 that hold it.
    private static int Whole(int side) => (side + 15) / 16 * 16;

    private bool IsWrittenAsAJpeg(int width, int height) => !isExact && Math.Max(width, height) <= MostOfAJpeg;

    private SampleRow SampleRows()
    {
        var rows = new LossyRows(File);
        var rgb = new byte[3 * PixelWidth];
        var alphas = new byte[HasSoftMask ? PixelWidth : 0];
        return (row, colour, alpha) =>
        {
            rows.CopyRgb(row, rgb);
            Widen(rgb, colour);
            if (alphas.Length > 0)
            {
                rows.CopyAlphas(row, alphas);
                Widen(alphas, alpha);
            }
        };

        static void Widen(byte[] from, Span<ushort> to)
        {
            for (var i = 0; i < from.Length; i++)
            {
                to[i] = from[i];
            }
        }
    }

    private byte[]? Mask(LossyRows rows)
    {
        if (!HasSoftMask)
        {
            return null;
        }

        var mask = new byte[PixelWidth * PixelHeight];
        for (var y = 0; y < PixelHeight; y++)
        {
            rows.CopyAlphas(y, mask.AsSpan(y * PixelWidth, PixelWidth));
        }

        return mask;
    }

    private ImageStreams Streams(int width, int height, PdfReference? profile, byte[] jpeg, byte[]? mask) => new(
        new PdfStream(ImageStreams.Dictionary(width, height, ColourSpace(profile), 8), jpeg) { EncodedWith = new PdfName("DCTDecode") },
        mask is null ? null : new PdfStream(ImageStreams.Dictionary(width, height, new PdfName("DeviceGray"), 8), mask));
}
