using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Text;

namespace Maviray.Pdf.Tests.Elements;

// Fallback families in the Text element (spec TX-04; P2.20 plan, ruling 9): each family matched as the first is, an
// unregistered one failing as the first would, and a fallback's substituted face reported only when it draws. Noto
// Sans is the first family, and DejaVu Sans, which has the check mark, the fallback.
public sealed class FallbackTextTests
{
    private static readonly FontRegistry Fonts = new FontRegistry()
        .Register("Noto Sans", File.ReadAllBytes(TestFonts.NotoSansPath("Regular")))
        .Register("Noto Sans", File.ReadAllBytes(TestFonts.NotoSansPath("Bold")))
        .Register("DejaVu Sans", File.ReadAllBytes(TestFonts.DejaVuSansPath("Regular")))
        .Register("DejaVu Sans", File.ReadAllBytes(TestFonts.DejaVuSansPath("Bold")))
        .Register("Symbols", File.ReadAllBytes(TestFonts.DejaVuSansPath("Regular")));

    [Fact]
    public void AnUnregisteredFallbackFailsLikeAnUnregisteredFamily()
    {
        var error = Assert.Throws<LayoutException>(() => Draw("a ✓", new TextStyle().FontFamily("Noto Sans", "Nope")));

        Assert.Contains("the font family 'Nope' isn't registered.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AFallbacksSubstitutedFaceIsReportedOnlyWhenItDraws()
    {
        var style = new TextStyle().FontFamily("Noto Sans", "Symbols").Bold();

        var drawn = Draw("fett ✓", style).Diagnostics;
        var unused = Draw("fett", style).Diagnostics;

        var substituted = Assert.Single(drawn, diagnostic => diagnostic.Kind == DiagnosticKind.FontFaceSubstituted);
        Assert.Contains("'Symbols'", substituted.Message, StringComparison.Ordinal);
        Assert.Empty(unused);
    }

    [Fact]
    public void ACharacterNoFontHasIsMissingFromTheFirstFont()
    {
        var diagnostics = Draw("a 中", new TextStyle().FontFamily("Noto Sans", "DejaVu Sans")).Diagnostics;

        var missing = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticKind.MissingGlyph, missing.Kind);
        Assert.StartsWith("NotoSans-Regular has no glyph for U+4E2D", missing.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AFamilyNamedTwiceDrawsAsOnce()
    {
        var call = Assert.Single(Draw("a ✓", new TextStyle().FontFamily("Noto Sans", "Noto Sans", "DejaVu Sans")).Calls);

        var runs = call.Layout!.Lines[call.LineIndex].Runs;
        Assert.Equal([0, 2], runs.Select(run => run.FontIndex));
    }

    /// <summary>The text lines drawn, and the diagnostics raised, for one page of <paramref name="text"/> in <paramref name="style"/>.</summary>
    private static (List<CanvasCall> Calls, List<Diagnostic> Diagnostics) Draw(string text, TextStyle style)
    {
        var element = new TextElement([new TextRun(TextRunKind.Text, text, new TextStyle())], style.FontSize(10), new TextStyle(), TextAlignment.Left, Fonts);
        var canvas = new RecordingCanvas();
        var diagnostics = new List<Diagnostic>();
        LayoutEngine.Generate([new PageSet(595, 842, new Margins(50, 50, 50, 50), null, null, element, null)], canvas, new DiagnosticSink(diagnostics.Add));
        return ([.. canvas.Pages.SelectMany(page => page.Calls).Where(call => call.Kind == "TextLine")], diagnostics);
    }
}
