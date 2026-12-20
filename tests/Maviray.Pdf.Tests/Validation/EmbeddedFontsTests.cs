using System.IO.Compression;
using System.Text;
using Maviray.Pdf.Fonts;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Writer;
using Xunit.Sdk;

namespace Maviray.Pdf.Tests.Validation;

// The embedded fonts' read-back (P3.28 plan, ruling 3): from the file alone, each font in the order the content first
// draws it, with its program, the CIDs its text draws and its ToUnicode texts.
public sealed class EmbeddedFontsTests
{
    [Fact]
    public void FontsReadBackInTheOrderTheyreDrawn()
    {
        var fonts = new FontRegistry()
            .Register("Noto Serif", TestFonts.NotoSerifPath("Regular"))
            .Register("DejaVu Sans TTC", TestFonts.DejaVuSansCollectionPath(), 1);
        var path = GeneratedFiles.Save(Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(fonts).Deterministic().Conformance(PdfConformance.PdfA2b));
            document.Page(page =>
            {
                page.Size(PageSize.A5);
                page.Margin(36);
                page.Content().Column(column =>
                {
                    column.Item().Text("office AVATAR").FontFamily("Noto Serif");
                    column.Item().Text("office").FontFamily("DejaVu Sans TTC").Bold();
                });
            });
        }).ToBytes());
        var files = Qpdf.FontFiles(path);

        var read = Qpdf.EmbeddedFonts(path);

        Assert.Equal(2, read.Count);
        var serif = read[0];
        Assert.EndsWith("+NotoSerif-Regular", serif.BaseFont, StringComparison.Ordinal);
        Assert.Equal(
            ("CIDFontType0", null, "FontFile3", "CIDFontType0C"),
            (serif.CidFontSubtype, serif.CidToGidMap, serif.FontFileKey, serif.FontFileSubtype));
        Assert.Equal(files.Single(file => file.Key == "FontFile3").Data, serif.Program);
        Assert.Equal(Enumerable.Range(1, 9), serif.DrawnCids);
        Assert.Equal(["o", "ffi", "c", "e", " ", "A", "V", "T", "R"], serif.DrawnCids.Select(cid => serif.ToUnicode[cid]));
        var dejaVu = read[1];
        Assert.EndsWith("+DejaVuSans-Bold", dejaVu.BaseFont, StringComparison.Ordinal);
        Assert.Equal(
            ("CIDFontType2", "Identity", "FontFile2", null),
            (dejaVu.CidFontSubtype, dejaVu.CidToGidMap, dejaVu.FontFileKey, dejaVu.FontFileSubtype));
        Assert.Equal(files.Single(file => file.Key == "FontFile2").Data, dejaVu.Program);
        Assert.Equal(Enumerable.Range(1, 4), dejaVu.DrawnCids);
        Assert.Equal(["o", "ffi", "c", "e"], dejaVu.DrawnCids.Select(cid => dejaVu.ToUnicode[cid]));
    }

    // Content the library doesn't write, in files built with the file writer (P3.28 review, minor 1).
    [Theory]
    [InlineData("crlf", "\r\n")]
    [InlineData("cr", "\r")]
    public void LinesEndingInACarriageReturnAreRead(string name, string end)
    {
        var path = GeneratedFiles.Save(
            PageWith(string.Join(end, "BT", "/F1 10 Tf", "20 20 Td", "<00010002> Tj", "ET")),
            name: $"{nameof(LinesEndingInACarriageReturnAreRead)}-{name}");

        var font = Assert.Single(Qpdf.EmbeddedFonts(path));

        Assert.Equal([1, 2], font.DrawnCids);
    }

    [Theory]
    [InlineData("several", "BT /F1 10 Tf 20 20 Td <0001> Tj ET")]
    [InlineData("unspaced", "BT\n/F1 10 Tf\n<0001>Tj\nET")]
    [InlineData("saved", "q 1 0 0 1 0 0 cm\nBT\n/F1 10 Tf\n<0001> Tj\nET\nQ")]
    public void ALineInAFormThatIsntReadFailsTheTool(string name, string content)
    {
        var path = GeneratedFiles.Save(PageWith(content), name: $"{nameof(ALineInAFormThatIsntReadFailsTheTool)}-{name}");

        var failure = Assert.ThrowsAny<XunitException>(() => Qpdf.EmbeddedFonts(path));

        Assert.Contains("in a form that isn't read", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void FontsInheritedFromThePageTreeAreRead()
    {
        var path = GeneratedFiles.Save(PageWith("BT\n/F1 10 Tf\n<0003> Tj\nET", inherited: true));

        var font = Assert.Single(Qpdf.EmbeddedFonts(path));

        Assert.Equal([3], font.DrawnCids);
    }

    // The font is part of the graphics state, so Q restores the font q saved.
    [Fact]
    public void QRestoresTheFontQSaved()
    {
        var path = GeneratedFiles.Save(PageWith("BT\n/F1 10 Tf\nET\nq\nBT\n/F2 10 Tf\n<0001> Tj\nET\nQ\nBT\n<0002> Tj\nET"));

        var fonts = Qpdf.EmbeddedFonts(path);

        Assert.Equal(2, fonts.Count);
        Assert.EndsWith("+DejaVuSans-Bold", fonts[0].BaseFont, StringComparison.Ordinal);
        Assert.Equal([1], fonts[0].DrawnCids);
        Assert.EndsWith("+DejaVuSans", fonts[1].BaseFont, StringComparison.Ordinal);
        Assert.Equal([2], fonts[1].DrawnCids);
    }

    [Fact]
    public void AQWithoutAQBeforeItFailsTheTool()
    {
        var path = GeneratedFiles.Save(PageWith("Q\nBT\n/F1 10 Tf\n<0001> Tj\nET"));

        var failure = Assert.ThrowsAny<XunitException>(() => Qpdf.EmbeddedFonts(path));

        Assert.Contains("A Q has no q before it", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ASimpleFontFailsTheToolByItsMessage()
    {
        var path = GeneratedFiles.Save(PageWith("BT\n/F3 10 Tf\n<0041> Tj\nET"));

        var failure = Assert.ThrowsAny<XunitException>(() => Qpdf.EmbeddedFonts(path));

        Assert.Contains("isn't a Type 0 font with one descendant", failure.Message, StringComparison.Ordinal);
    }

    // One page drawn by the content given. /F1 is DejaVu Sans and /F2 DejaVu Sans Bold, each with CIDs 1 to 3 for A, B and
    // C, and /F3 is Helvetica, a simple font. The fonts and the media box are on the page, or, when inherited, on the page
    // tree's root.
    private static byte[] PageWith(string content, bool inherited = false)
    {
        var destination = new MemoryStream();
        var options = new PdfWriterOptions { CompressionLevel = CompressionLevel.NoCompression };
        using (var file = new PdfFileWriter(destination, options))
        {
            var fonts = new FontResources(file);
            var fontNames = new PdfDictionary();
            foreach (var style in new[] { "Regular", "Bold" })
            {
                var source = TestFonts.DejaVuSans(style);
                var font = fonts.Embed(source);
                foreach (var letter in "ABC")
                {
                    font.Encode(source.GetGlyphId(letter), letter);
                }

                fontNames.Set(fonts.NameOf(font), fonts.ReferenceOf(font));
            }

            fontNames.Set(fonts.NameOf(StandardFont.Helvetica), fonts.ReferenceOf(StandardFont.Helvetica));
            var pages = file.Reserve();
            var page = new PdfDictionary()
                .Set(PdfName.Type, PdfName.Page)
                .Set(PdfName.Parent, pages)
                .Set(PdfName.Contents, file.Write(new PdfStream(new PdfDictionary(), Encoding.Latin1.GetBytes(content))));
            var tree = new PdfDictionary().Set(PdfName.Type, PdfName.Pages).Set(PdfName.Count, new PdfInteger(1));
            (inherited ? tree : page)
                .Set(PdfName.MediaBox, new PdfArray(new PdfInteger(0), new PdfInteger(0), new PdfInteger(100), new PdfInteger(100)))
                .Set(PdfName.Resources, new PdfDictionary().Set(PdfName.Font, fontNames));
            file.Write(pages, tree.Set(PdfName.Kids, new PdfArray(file.Write(page))));
            fonts.WriteAll();
            file.Close(file.Write(new PdfDictionary().Set(PdfName.Type, PdfName.Catalog).Set(PdfName.Pages, pages)));
        }

        return destination.ToArray();
    }
}
