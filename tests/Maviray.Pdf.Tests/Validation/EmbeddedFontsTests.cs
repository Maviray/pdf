using Maviray.Pdf.Fonts;
using Maviray.Pdf.Tests.Fonts;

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
}
