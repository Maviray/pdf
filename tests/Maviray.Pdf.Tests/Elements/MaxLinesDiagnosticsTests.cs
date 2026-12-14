using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Fonts.Layout;
using Maviray.Pdf.Text;

namespace Maviray.Pdf.Tests.Elements;

// What a text with a line limit reports (spec L-14, TX-04, KL-03, PA-02; P3.14's final review): what its drawn lines
// hold, as they are drawn, so text after the limit says nothing, and a fallback that draws only the ellipsis is named.
// Noto Sans is the first family. Symbols is DejaVu Sans, which has the check mark and U+2026, registered upright only,
// so bold text matches a substitute; Test Font has neither U+2026 nor a full stop; Damaged has the check mark and a
// GPOS table that can't be read.
public sealed class MaxLinesDiagnosticsTests
{
    // Version 2.0, which no GPOS reader accepts.
    private static readonly byte[] Unreadable = TestLayoutBytes.Words(2, 0, 0, 0, 0, 0, 0);

    private static readonly FontRegistry Fonts = new FontRegistry()
        .Register("Noto Sans", File.ReadAllBytes(TestFonts.NotoSansPath("Regular")))
        .Register("Noto Sans", File.ReadAllBytes(TestFonts.NotoSansPath("Bold")))
        .Register("Symbols", File.ReadAllBytes(TestFonts.DejaVuSansPath("Regular")))
        .Register("Test Font", new TestFontBuilder().Build())
        .Register("Damaged", new TestFontBuilder().Map(0x2713, 2).Table("GPOS", Unreadable).Build());

    [Fact]
    public void AMissingGlyphInDroppedTextIsntReported()
    {
        Assert.Empty(Draw("a\n\u4E2D", new TextStyle(), 1));
        Assert.Equal(DiagnosticKind.MissingGlyph, Assert.Single(Draw("a\n\u4E2D", new TextStyle(), 2)).Kind);
    }

    // Two lines fit a page, so the third, with the missing glyph, is drawn on page 2 and reported there.
    [Fact]
    public void AMissingGlyphIsReportedOnThePageThatDrawsIt()
    {
        var missing = Assert.Single(Draw("a\nb\n\u4E2D\nd", new TextStyle(), 3, contentHeight: 24));

        Assert.Equal((DiagnosticKind.MissingGlyph, 2), (missing.Kind, missing.PageNumber));
    }

    // Test Font has no ellipsis, so the bold text's comes from Symbols, whose substitute is named.
    [Fact]
    public void AFallbackThatDrawsOnlyTheEllipsisIsReported()
    {
        var diagnostics = Draw("AB\nAB", new TextStyle().FontFamily("Test Font", "Symbols").Bold(), 1);

        Assert.Contains(diagnostics, diagnostic => diagnostic.Kind == DiagnosticKind.FontFaceSubstituted && diagnostic.Message.Contains("'Symbols'", StringComparison.Ordinal));
    }

    [Fact]
    public void AFallbackThatDrawsOnlyDroppedTextIsntReported()
    {
        var style = new TextStyle().FontFamily("Noto Sans", "Symbols").Bold();

        Assert.Empty(Draw("fett\n\u2713", style, 1));
        Assert.Equal(DiagnosticKind.FontFaceSubstituted, Assert.Single(Draw("fett\n\u2713", style, 2)).Kind);
    }

    [Fact]
    public void AFontThatDrawsOnlyDroppedTextSaysNothingOfItsTables()
    {
        var style = new TextStyle().FontFamily("Noto Sans", "Damaged").Kerning();

        Assert.Empty(Draw("ab\n\u2713", style, 1));
        Assert.Equal(DiagnosticKind.FontFeaturesIgnored, Assert.Single(Draw("ab\n\u2713", style, 2)).Kind);
    }

    /// <summary>
    /// The diagnostics of <paramref name="text"/> in <paramref name="style"/> at 10 pt, cut to <paramref name="lines"/>
    /// lines, on pages whose content is <paramref name="contentHeight"/> high.
    /// </summary>
    private static List<Diagnostic> Draw(string text, TextStyle style, int lines, double contentHeight = 742)
    {
        var element = new TextElement([new TextRun(TextRunKind.Text, text, new TextStyle())], style.FontSize(10).LineHeight(1.2), new TextStyle(), TextAlignment.Left, Fonts, 1, 1, format: new ParagraphFormat(MaxLines: lines));
        var diagnostics = new List<Diagnostic>();
        LayoutEngine.Generate([new PageSet(595, contentHeight + 100, new Margins(50, 50, 50, 50), null, null, element, null)], new RecordingCanvas(), new DiagnosticSink(diagnostics.Add));
        return diagnostics;
    }
}
