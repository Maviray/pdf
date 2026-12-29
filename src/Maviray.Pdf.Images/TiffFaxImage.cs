using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// A page of fax data, which the PDF holds as such (spec TF-04): the page's own data where every viewer reads it (P4.14 plan,
/// ruling 4), and otherwise its pixels in Group 4.
/// </summary>
/// <param name="source">The page, one that <see cref="Fits"/>.</param>
/// <param name="kept">The data that the PDF holds, from <see cref="Keep"/>, or null.</param>
internal sealed class TiffFaxImage(TiffSource source, ReadOnlyMemory<byte>? kept) : TiffImage(source)
{
    // PDFium and pdf.js don't show more in fax data.
    private const int LongestSide = 65_535;

    // Two-dimensional Group 3 data says of each row how it is coded, so the number of them that /K gives isn't used. This is
    // the one that T.4 has for the finer resolution.
    private const int RowsToOneOfItsOwn = 4;

    /// <summary>Whether every viewer shows the page as fax data. poppler's <c>pdfimages</c> gets it wrong under a palette.</summary>
    public static bool Fits(TiffPage page) =>
        page.IsFax && page.Colours != TiffColours.Palette && Math.Max(page.Width, page.Height) <= LongestSide;

    /// <summary>
    /// The page's data up to its last row, or null where that isn't in one strip or tile as wide as the page, or has what not
    /// every viewer gets right. The page is decoded whole, as every other is when it is read.
    /// </summary>
    /// <param name="page">The page, one that <see cref="Fits"/>.</param>
    /// <param name="segments">Its strips or tiles.</param>
    /// <param name="pixels">What decodes them.</param>
    /// <exception cref="NotSupportedException">The data is of a kind that the library doesn't read.</exception>
    /// <exception cref="InvalidDataException">The data is damaged.</exception>
    public static ReadOnlyMemory<byte>? Keep(TiffPage page, ReadOnlyMemory<byte>[] segments, TiffPixels pixels)
    {
        if (segments.Length > 1 || page.SegmentWidth != page.Width)
        {
            pixels.IsOpaque();
            return null;
        }

        using var data = new TiffFaxData(page);
        data.Start(segments[0], 0);
        var row = new byte[page.SegmentRowBytes];
        for (var y = 0; y < page.Height; y++)
        {
            data.Read(row);
        }

        // Not in one expression: null would become an empty memory there, and not none.
        if (!data.IsPlain)
        {
            return null;
        }

        return segments[0][..data.Used];
    }

    public override ImageStreams AsItIs(PdfReference? profile)
    {
        var parameters = new PdfDictionary();
        void Set(string key, PdfObject value) => parameters.Set(new PdfName(key), value);
        var page = Source.Page;
        Set("K", new PdfInteger(kept is null || page.Compression == TiffPage.Group4 ? -1 : page.IsTwoDimensional ? RowsToOneOfItsOwn : 0));
        Set("Columns", new PdfInteger(page.Width));
        Set("Rows", new PdfInteger(page.Height));
        if (kept is not null)
        {
            if (page.Compression == TiffPage.Huffman)
            {
                Set("EncodedByteAlign", PdfBoolean.True);
            }

            Set("EndOfBlock", PdfBoolean.False);
            if (page.Colours == TiffColours.BlackIsZero)
            {
                Set("BlackIs1", PdfBoolean.True);
            }
        }

        var dictionary = ImageStreams.Dictionary(page.Width, page.Height, ColourSpace(profile), page.Bits)
            .Set(new PdfName("DecodeParms"), parameters);
        var data = kept ?? Group4Encoder.Encode(Decode().Colour, page.Width, page.Height);
        return new ImageStreams(new PdfStream(dictionary, data) { EncodedWith = new PdfName("CCITTFaxDecode") }, null);
    }
}
