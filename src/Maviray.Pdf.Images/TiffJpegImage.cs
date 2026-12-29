using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// A JPEG page whose data goes into the PDF unchanged (spec TF-05). The page's fields say what it holds, and the PDF passes that
/// on: red, green and blue by <c>/ColorTransform 0</c>, and white as 0 by <c>/Decode</c>. CMYK isn't inverted, unlike a JPEG
/// file's. It is scaled as a JPEG file is, to a JPEG, whether or not the document asks for exact pixels (IF-04).
/// </summary>
/// <param name="source">The page, one that <see cref="TiffWholeJpeg.Of"/> has a JPEG for.</param>
internal sealed class TiffJpegImage(TiffSource source) : TiffImage(source)
{
    /// <summary>All of the page's data in one JPEG. It is put together again for each call, as other images are decoded again, so
    /// that the data isn't held twice.</summary>
    public JpegImage Jpeg => TiffWholeJpeg.Of(Source.Page, Source.Segments)!;

    public override ImageStreams AsItIs(PdfReference? profile)
    {
        var streams = Streams(PixelWidth, PixelHeight, profile, Jpeg.Data);
        if (Source.Page.Colours == TiffColours.Rgb)
        {
            streams.Colours.Dictionary.Set(
                new PdfName("DecodeParms"), new PdfDictionary().Set(new PdfName("ColorTransform"), new PdfInteger(0)));
        }

        return streams;
    }

    /// <summary>As <see cref="JpegImage.Downsampled"/>: red, green and blue become YCbCr, which PDF takes a JPEG for.</summary>
    public override ImageStreams? Downsampled(int width, int height, int quality, PdfReference? profile, out string? problem)
    {
        var colours = Source.Page.Colours == TiffColours.YCbCr ? JpegColours.YCbCr : JpegColours.AsStored;
        return Jpeg.Scaled(width, height, quality, colours, out problem) is { } data ? Streams(width, height, profile, data) : null;
    }

    private ImageStreams Streams(int width, int height, PdfReference? profile, ReadOnlyMemory<byte> data)
    {
        var streams = LossyStreams.Of(width, height, ColourSpace(profile), data, null);
        if (Source.Page.Colours == TiffColours.WhiteIsZero)
        {
            streams.Colours.Dictionary.Set(new PdfName("Decode"), new PdfArray(new PdfInteger(1), new PdfInteger(0)));
        }

        return streams;
    }
}
