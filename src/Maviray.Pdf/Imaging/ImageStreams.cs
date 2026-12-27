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
    /// The same, or null where that takes more than <paramref name="most"/> bytes. Of compressed copies it holds no more than
    /// that many bytes, for both streams together.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="file"/> is null.</exception>
    public ImageStreams? Encoded(PdfFileWriter file, long most)
    {
        ArgumentNullException.ThrowIfNull(file);
        using var buffer = new BoundedBuffer((int)Math.Min(most, Array.MaxLength));
        if (file.Encoded(Colours, buffer) is not { } colours)
        {
            return null;
        }

        var mask = Mask is null ? null : file.Encoded(Mask, buffer);
        if (Mask is not null && mask is null)
        {
            return null;
        }

        // Streams that are written as they are aren't in the buffer.
        var encoded = new ImageStreams(colours, mask);
        return encoded.Length <= most ? encoded : null;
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
