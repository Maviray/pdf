using System.Text;
using Maviray.Pdf.Fonts;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Fonts.Cff;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Writer;

/// <summary>
/// Embedded CFF fonts checked by tools we didn't write (spec F-13, CF-03, CF-04; P3.25 plan, Task 3): qpdf accepts the
/// file; pdffonts reports an embedded, subset, Unicode-mapped CID Type 0C font; pdftotext and PDFium copy the line out;
/// and fontTools reads the program out of the PDF and finds every glyph as in the source.
/// </summary>
public sealed class EmbeddedCffFontValidationTests
{
    // Ruling 16's lines: the one EmbeddedFontValidationTests sets in Noto Sans, and one whose glyphs come from four of
    // the CJK font's Font DICTs.
    internal const string SerifLine = "Gr\u00FC\u00DFe aus K\u00F6ln: \u00C4pfel, \u00D6l und \u00DCberma\u00DF";
    internal const string CjkLine = "\u4ED6\u4EEC\u4EE5\u4E3A\u4E2D\u4EAC\u4EBA\u4E5F\u4E0D\u4E89\u3002 Noto 2026";

    [Fact]
    public void ALineOfNotoSerifPassesQpdfPdffontsAndPdftotext() =>
        CheckLine(TestFonts.NotoSerif("Regular"), SerifLine, @"^[A-Z]{6}\+NotoSerif-Regular$");

    [Fact]
    public void ALineOfTheCjkFontPassesThem() =>
        CheckLine(TestFonts.NotoSansCjkCut(), CjkLine, @"^[A-Z]{6}\+NotoSansCJKsc-Regular$");

    // The program fontTools reads is the one in the PDF, its glyphs the CIDs': .notdef, then each character's glyph once,
    // in the order the line first uses it.
    [Theory]
    [InlineData("Noto Serif", 1)]
    [InlineData("Noto Sans CJK", 4)]
    public void EachProgramAgreesWithFontTools(string family, int fontDicts)
    {
        var (font, fontPath, line) = family == "Noto Serif"
            ? (TestFonts.NotoSerif("Regular"), TestFonts.NotoSerifPath("Regular"), SerifLine)
            : (TestFonts.NotoSansCjkCut(), TestFonts.NotoSansCjkCutPath(), CjkLine);
        var path = GeneratedFiles.SaveAs(EmbeddedFontValidationTests.OneLine(font, line), $"-{fontDicts}.pdf");

        var file = Assert.Single(Qpdf.FontFiles(path));

        Assert.Equal(("FontFile3", "CIDFontType0C"), (file.Key, file.Subtype));
        ushort[] glyphs = [0, .. line.EnumerateRunes().Select(rune => font.GetGlyphId(rune.Value)).Distinct()];
        Assert.Equal((glyphs.Length, fontDicts), FontTools.CheckCidProgram(fontPath, file.Data, glyphs));
    }

    [Fact]
    public void AWholeCffFontIsEmbeddedButNotSubset()
    {
        var bytes = new TestFontBuilder().FsType(0x0100).CffOutlines(new TestCffBuilder().Build().Data).Build();
        var path = GeneratedFiles.Save(EmbeddedFontValidationTests.OneLine(TrueTypeFont.Load(bytes), "AB A"));

        Qpdf.Check(path);
        var font = Assert.Single(Poppler.ListFonts(path));
        Assert.Equal("TestFont-Regular", font.Name);
        Assert.Equal("CID Type 0C", font.Type);
        Assert.True(font.Embedded, "pdffonts reports the font as not embedded.");
        Assert.False(font.Subset, "pdffonts reports the whole font as a subset.");
        Assert.True(font.Unicode, "pdffonts reports the font as not Unicode-mapped.");
        Assert.Equal("AB A", Poppler.ExtractText(path));
    }

    private static void CheckLine(TrueTypeFont font, string line, string name, [System.Runtime.CompilerServices.CallerMemberName] string test = "")
    {
        var path = GeneratedFiles.Save(EmbeddedFontValidationTests.OneLine(font, line), name: test);

        Qpdf.Check(path);
        var report = Assert.Single(Poppler.ListFonts(path));
        Assert.Equal("CID Type 0C", report.Type);
        Assert.True(report.Embedded, "pdffonts reports the font as not embedded.");
        Assert.True(report.Subset, "pdffonts reports the font as not subset.");
        Assert.True(report.Unicode, "pdffonts reports the font as not Unicode-mapped.");
        Assert.Matches(name, report.Name);
        Assert.Equal(line, Poppler.ExtractText(path));
        Assert.Contains(line, Pdfium.Text(path, 1), StringComparison.Ordinal);
    }
}
