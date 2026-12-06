using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Font fallback in documents (spec TX-04; P2.20 plan, Task 2), on A4 with Noto Sans at 10 pt and DejaVu Sans as its
// fallback: what poppler reads back, which fonts are embedded, where lines stand, and PDF/A.
public sealed class FontFallbackDocumentTests
{
    private const string Symbols = "Lieferung ✓ Montage ✗ Zahlung ≤ 30 Tage, Rabatt ≥ 2 % → Seite 2";

    private static readonly FontRegistry Fonts = new FontRegistry()
        .RegisterNotoSans()
        .Register("DejaVu Sans", File.ReadAllBytes(TestFonts.DejaVuSansPath("Regular")))
        .Register("DejaVu Sans", File.ReadAllBytes(TestFonts.DejaVuSansPath("Bold")), FontWeight.Bold);

    [Fact]
    public void SymbolsComeFromTheFallbackAndCopyOut()
    {
        var path = GeneratedFiles.Save(Plain(page => page.Content().Text(Symbols)).ToBytes());

        Assert.Equal(Symbols, Poppler.ExtractText(path).Trim('\f', '\n', '\r', ' '));
        var fonts = Poppler.ListFonts(path).Select(font => font.Name.Split('+')[^1]).Order().ToList();
        Assert.Equal(["DejaVuSans", "NotoSans-Regular"], fonts);
    }

    [Fact]
    public void ABoldFallbackUsesItsBoldFace()
    {
        var diagnostics = new List<Diagnostic>();
        var path = GeneratedFiles.Save(Plain(page => page.Content().Text("fett ✓").Bold(), diagnostics).ToBytes());

        Assert.Contains("DejaVuSans-Bold", Poppler.ListFonts(path).Select(font => font.Name.Split('+')[^1]));
        Assert.Empty(diagnostics);
    }

    [Fact]
    public void OnlyFontsThatDrawAreEmbedded()
    {
        var path = GeneratedFiles.Save(Plain(page => page.Content().Text("ohne Symbole")).ToBytes());

        Assert.Equal(["NotoSans-Regular"], Poppler.ListFonts(path).Select(font => font.Name.Split('+')[^1]));
    }

    [Fact]
    public void ASpanCanNameItsOwnFallbacks()
    {
        var diagnostics = new List<Diagnostic>();
        var path = GeneratedFiles.Save(Plain(
            page => page.Content().Text(text => text.Span("✓").FontFamily("Noto Sans", "DejaVu Sans")),
            diagnostics,
            fallback: false).ToBytes());

        Assert.Contains("DejaVuSans", Poppler.ListFonts(path).Select(font => font.Name.Split('+')[^1]));
        Assert.Empty(diagnostics);
    }

    [Fact]
    public void LinesWithFallbackGlyphsAreAsFarApartAsOthers()
    {
        var path = GeneratedFiles.Save(Plain(page => page.Content().Text("Zeile 1 ✓\nZeile 2\nZeile 3 ✓\nZeile 4\nZeile 5 ✓")).ToBytes());

        var tops = Poppler.Words(path, 1).Where(word => word.Text == "Zeile").Select(word => word.YMin).ToList();

        Assert.Equal(5, tops.Count);
        var pitch = tops[1] - tops[0];
        Assert.All(tops.Zip(tops.Skip(1), (above, below) => below - above), step => Assert.Equal(pitch, step, 0.01));
    }

    [Fact]
    public void APdfADocumentWithFallbackPassesVeraPdf()
    {
        var path = GeneratedFiles.Save(Plain(page => page.Content().Text(Symbols), conformance: PdfConformance.PdfA2b).ToBytes());

        VeraPdf.Check(path, "2b");

        var error = Assert.Throws<LayoutException>(() => Plain(page => page.Content().Text(Symbols + " 中"), conformance: PdfConformance.PdfA2b).ToBytes());
        Assert.Contains("NotoSans-Regular has no glyph for U+4E2D", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ASpanWithItsOwnFamilyLosesTheInheritedFallbacks()
    {
        var diagnostics = new List<Diagnostic>();
        Plain(page => page.Content().Text(text => text.Span("✓").FontFamily("Noto Sans")), diagnostics).ToBytes();

        var missing = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticKind.MissingGlyph, missing.Kind);
        Assert.Contains("U+2713", missing.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A document of A4 pages with margins of 20 mm and Noto Sans at 10 pt, with DejaVu Sans as its fallback unless
    /// <paramref name="fallback"/> is false, filled by <paramref name="fill"/>.
    /// </summary>
    private static Document Plain(
        Action<PageBuilder> fill,
        List<Diagnostic>? diagnostics = null,
        bool fallback = true,
        PdfConformance? conformance = null) => Document.Create(document =>
    {
        document.Settings(settings =>
        {
            settings.Fonts(Fonts).Deterministic().OnDiagnostic(diagnostic => diagnostics?.Add(diagnostic));
            if (conformance is { } level)
            {
                settings.Conformance(level);
            }
        });
        document.Page(page =>
        {
            page.Size(PageSize.A4);
            page.Margin(20, Unit.Millimetre);
            page.DefaultTextStyle(style => (fallback ? style.FontFamily("Noto Sans", "DejaVu Sans") : style.FontFamily("Noto Sans")).FontSize(10));
            fill(page);
        });
    });
}
