using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// An image as a PDF holds it: the stream of its colours, and the stream of its soft mask, or null without one. An image
/// can be written as its file gives it or scaled down, and the shorter is kept (spec DS-02).
/// </summary>
internal sealed record ImageStreams(PdfStream Colours, PdfStream? Mask)
{
    /// <summary>The bytes of data in both streams.</summary>
    public long Length => (long)Colours.Data.Length + (Mask?.Data.Length ?? 0);

    /// <summary>The first six entries of an image's dictionary, which every image has.</summary>
    public static PdfDictionary Dictionary(int width, int height, PdfObject colourSpace, int bits) =>
        new PdfDictionary()
            .Set(PdfName.Type, new PdfName("XObject"))
            .Set(PdfName.Subtype, new PdfName("Image"))
            .Set(new PdfName("Width"), new PdfInteger(width))
            .Set(new PdfName("Height"), new PdfInteger(height))
            .Set(new PdfName("ColorSpace"), colourSpace)
            .Set(new PdfName("BitsPerComponent"), new PdfInteger(bits));

    /// <summary>The same streams with their data as <paramref name="file"/> would write it, so that <see cref="Length"/> is
    /// what they take there.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="file"/> is null.</exception>
    public ImageStreams Encoded(PdfFileWriter file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return new ImageStreams(file.Encoded(Colours), Mask is null ? null : file.Encoded(Mask));
    }

    /// <summary>
    /// Writes the image under <paramref name="reference"/>, and before it its soft mask, whose object is reserved now.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="file"/> or <paramref name="reference"/> is null.</exception>
    public void Write(PdfFileWriter file, PdfReference reference)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(reference);
        if (Mask is not null)
        {
            var mask = file.Reserve();
            file.Write(mask, Mask);
            Colours.Dictionary.Set(new PdfName("SMask"), mask);
        }

        file.Write(reference, Colours);
    }
}
