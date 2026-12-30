using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// A JPEG page whose data the PDF can't hold as it is (spec TF-05): it is decoded, and written as a JPEG of quality 90, with its
/// alphas as a soft mask without loss. In a document that asks for exact pixels, or where no JPEG can be as large, it is written
/// without loss, as every other TIFF is (IF-04).
/// </summary>
internal sealed class TiffLossyImage(TiffSource source, bool isExact = false) : TiffImage(source)
{
    public override RasterImage WithExactPixels => new TiffLossyImage(Source, isExact: true);

    // The chroma stays as fine as the first strip or tile has it, and that of red, green and blue as fine as the luma.
    private (int Horizontal, int Vertical) LumaFactors =>
        Source.Page.Colours == TiffColours.YCbCr ? TiffJpegData.Decode(Source.Page, Source.Segments[0], 0).LumaFactors : (1, 1);

    public override ImageStreams AsItIs(PdfReference? profile)
    {
        if (!IsWrittenAsAJpeg(PixelWidth, PixelHeight))
        {
            return base.AsItIs(profile);
        }

        var (colour, mask) = Decode();
        return LossyStreams.Of(PixelWidth, PixelHeight, ColourSpace(profile), colour, mask, LumaFactors, LossyStreams.Quality);
    }

    public override ImageStreams? Downsampled(int width, int height, int quality, PdfReference? profile, out string? problem)
    {
        if (!IsWrittenAsAJpeg(width, height))
        {
            return base.Downsampled(width, height, quality, profile, out problem);
        }

        var decoded = Layout.Expanded.Size(PixelWidth, PixelHeight);
        return LossyStreams.Scaled(
            this, () => Samples().CopyRow, decoded, width, height, ColourSpace(profile), LumaFactors, quality, out problem);
    }

    private bool IsWrittenAsAJpeg(int width, int height) => !isExact && LossyStreams.Fits(width, height);
}
