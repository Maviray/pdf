using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Fonts.Layout;

namespace Maviray.Pdf.Tests.Fluent;

// A font's layout table that can't be read (P3 kerning, ligatures and benchmarks spec, KL-03; P3.3 plan, ruling 6): the
// font draws without it, and the document's diagnostics name the font and the table once, when text that kerns draws.
public sealed class FontFeaturesIgnoredTests
{
    // Version 2.0, which no GDEF, GSUB or GPOS reader accepts.
    private static readonly byte[] Damaged = TestLayoutBytes.Words(2, 0, 0, 0, 0, 0, 0);

    [Fact]
    public void ADamagedGposIsReportedOnce()
    {
        var diagnostic = Assert.Single(Render(new TestFontBuilder().Table("GPOS", Damaged), kerning: true, pages: 2));

        Assert.Equal(DiagnosticKind.FontFeaturesIgnored, diagnostic.Kind);
        Assert.Equal("TestFont-Regular's GPOS table can't be read, so its text isn't kerned.", diagnostic.Message);
    }

    [Fact]
    public void TheLegacyTableIsNamedWhenItKerns()
    {
        var font = new TestFontBuilder().Table("GPOS", Damaged).Table("kern", new TestKernBuilder().Subtable(0x0001, (2, 3, -50)).Build());

        Assert.Equal(
            "TestFont-Regular's GPOS table can't be read, so its text is kerned by its kern table.",
            Assert.Single(Render(font, kerning: true)).Message);
    }

    // A GPOS with a kern lookup that GDEF's damage leaves skipping no marks, and a damaged GSUB: both are named, for text
    // that kerns and ligates.
    [Fact]
    public void EachDamagedTableIsReported()
    {
        var seen = Render(new TestFontBuilder().Table("GDEF", Damaged).Table("GSUB", Damaged).Table("GPOS", Gpos("kern")), kerning: true, ligatures: true);

        Assert.Equal(
            [
                "TestFont-Regular's GDEF table can't be read, so its kerning skips no marks.",
                "TestFont-Regular's GSUB table can't be read, so its text has no ligatures.",
            ],
            seen.Select(d => d.Message));
    }

    // P3.3's deferred minor (P3.4 plan, Task 7): GDEF only changes kerning through GPOS's kern lookups, so a font without
    // them says nothing of a damaged GDEF; with one, it does.
    [Fact]
    public void GdefIsReportedOnlyWhereKerningUsesIt()
    {
        Assert.Empty(Render(new TestFontBuilder().Table("GDEF", Damaged).Table("GPOS", Gpos("mark")), kerning: true));
        Assert.Equal(
            "TestFont-Regular's GDEF table can't be read, so its kerning skips no marks.",
            Assert.Single(Render(new TestFontBuilder().Table("GDEF", Damaged).Table("GPOS", Gpos("kern")), kerning: true)).Message);
    }

    // Text that doesn't kern reads no layout table, so a damaged one goes unsaid (Review Focus 5).
    [Fact]
    public void WithoutKerningNothingIsReported() =>
        Assert.Empty(Render(new TestFontBuilder().Table("GDEF", Damaged).Table("GPOS", Damaged), kerning: false, pages: 2));

    // KL-03: with ligatures on, a damaged GSUB is reported once, however many pages draw the font (P3.4 plan, ruling 8;
    // Review Focus 5).
    [Fact]
    public void ADamagedGsubIsReportedWithLigatures()
    {
        var diagnostic = Assert.Single(Render(new TestFontBuilder().Table("GSUB", Damaged), kerning: false, pages: 2, ligatures: true));

        Assert.Equal(DiagnosticKind.FontFeaturesIgnored, diagnostic.Kind);
        Assert.Equal("TestFont-Regular's GSUB table can't be read, so its text has no ligatures.", diagnostic.Message);
    }

    // Text without ligatures says nothing of GSUB, kerned or not.
    [Fact]
    public void ADamagedGsubIsSilentWithoutLigatures()
    {
        Assert.Empty(Render(new TestFontBuilder().Table("GSUB", Damaged), kerning: false, pages: 2));
        Assert.Empty(Render(new TestFontBuilder().Table("GSUB", Damaged), kerning: true, pages: 2));
    }

    // In PDF/A the font is still embedded and draws, so it is a diagnostic there too, and the file is written.
    [Fact]
    public void PdfAReportsIt() =>
        Assert.Equal(
            DiagnosticKind.FontFeaturesIgnored,
            Assert.Single(Render(new TestFontBuilder().Table("GPOS", Damaged), kerning: true, conformance: PdfConformance.PdfA2b)).Kind);

    // A GPOS whose one pair lookup, kerning A then B, is named by the feature tag.
    private static byte[] Gpos(string feature) =>
        new TestLayoutTable().Lookup(2, 0, TestLayoutBytes.KernPairs((2, 3, -50))).Feature(feature, [0], "latn").Build();

    private static List<Diagnostic> Render(TestFontBuilder font, bool kerning, int pages = 1, PdfConformance? conformance = null, bool ligatures = false)
    {
        var seen = new List<Diagnostic>();
        var fonts = new FontRegistry().Register("Test Font", font.Build());
        var bytes = Document.Create(document =>
        {
            document.Settings(settings =>
            {
                _ = settings.Fonts(fonts).OnDiagnostic(seen.Add);
                if (conformance is { } chosen)
                {
                    _ = settings.Conformance(chosen);
                }
            });
            for (var p = 0; p < pages; p++)
            {
                document.Page(page => page.Content().Text("AB AB").FontFamily("Test Font").Kerning(kerning).Ligatures(ligatures));
            }
        }).ToBytes();

        Assert.NotEmpty(bytes);
        return seen;
    }
}
