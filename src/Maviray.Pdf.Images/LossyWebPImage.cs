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
    public override RasterImage WithExactPixels => new LossyWebPImage(Digest, File, Layout, isExact: true);

    /// <summary>The canvas's colours and alphas. A transparent pixel has the colour of the visible one nearest to it (IF-03).</summary>
    public override (byte[] Colour, byte[]? Mask) Decode()
    {
        var rows = new LossyRows(File);
        var stride = 3 * PixelWidth;
        var colour = new byte[stride * PixelHeight];
        for (var y = 0; y < PixelHeight; y++)
        {
            rows.CopyRgb(y, colour.AsSpan(y * stride, stride));
        }

        var mask = Mask(rows);
        if (mask is not null)
        {
            HiddenColours.Spread(mask, PixelWidth, colour);
        }

        return (colour, mask);
    }

    public override ImageStreams AsItIs(PdfReference? profile)
    {
        if (!IsWrittenAsAJpeg(PixelWidth, PixelHeight))
        {
            return base.AsItIs(profile);
        }

        // Only where a pixel is hidden are the planes held whole. The others are read as the encoder goes.
        var rows = new LossyRows(File);
        var mask = Mask(rows);
        PlaneRow planes = mask is null || !mask.Contains((byte)0) ? rows.CopyPlane : new LossyPlanes(rows, mask, PixelWidth).CopyRow;
        var jpeg = JpegEncoder.Encode(planes, PixelWidth, PixelHeight, LossyStreams.Quality);
        return LossyStreams.Of(PixelWidth, PixelHeight, ColourSpace(profile), jpeg, mask);
    }

    public override ImageStreams? Downsampled(int width, int height, int quality, PdfReference? profile, out string? problem)
    {
        // The image itself is decoded a few rows at a time.
        return IsWrittenAsAJpeg(width, height)
            ? LossyStreams.Scaled(this, SampleRows, 0, width, height, ColourSpace(profile), (2, 2), quality, out problem)
            : base.Downsampled(width, height, quality, profile, out problem);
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

    private bool IsWrittenAsAJpeg(int width, int height) => !isExact && LossyStreams.Fits(width, height);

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
}
