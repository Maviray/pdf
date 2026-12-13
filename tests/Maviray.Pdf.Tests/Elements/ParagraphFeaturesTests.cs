using System.Text;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Text;

namespace Maviray.Pdf.Tests.Elements;

// A text's paragraph features on pages (spec PA-01, PA-02; P3.14 plan, rulings 3 to 5), in Noto Sans at 10 pt with a
// line height of 1.2, so each line is 12 pt. The texts are built from line feeds, so each line is a paragraph.
public sealed class ParagraphFeaturesTests
{
    private static readonly FontRegistry Fonts = new FontRegistry()
        .Register("Noto Sans", File.ReadAllBytes(TestFonts.NotoSansPath("Regular")));

    private static readonly TextStyle Base = new TextStyle().FontSize(10).LineHeight(1.2);

    private static readonly ParagraphFormat Spaced = new(Spacing: 6);

    private static readonly ParagraphFormat Indented = new(Indent: 20);

    // A1 to A3 end 48 pt down, at the content's foot, so the 6 pt after A3 takes no room there, and A4 starts page 2 at
    // its top. Without spacing, four lines would fit.
    [Fact]
    public void TheSpacingIsntCarriedOverAPageBreak()
    {
        var pages = Pages(Text(Lines("A", 5), Spaced, orphans: 1, widows: 1), 48);

        Assert.Equal([["A1", "A2", "A3"], ["A4", "A5"]], Texts(pages));
        Assert.Equal(pages[0][0].Y, pages[1][0].Y);
    }

    [Fact]
    public void AMeasuredHeightEndsAtItsLastLine()
    {
        var partial = ElementCanvas.Draw(Text(Lines("A", 5), Spaced, orphans: 1, widows: 1), new Size(495, 50)).Measurement;
        var full = ElementCanvas.Draw(Text(Lines("A", 2), Spaced, orphans: 1, widows: 1), new Size(495, 50)).Measurement;

        Assert.Equal((Fit.Partial, 48.0), (partial.Fit, partial.Size.Height));
        Assert.Equal((Fit.Full, 30.0), (full.Fit, full.Size.Height));
    }

    // Review Focus 4: A1 to A4 fit 66 pt, and the widow rule keeps three, whose height ends at A3's foot.
    [Fact]
    public void WidowsAndOrphansCountOnlyTheSpacingBetweenKeptLines()
    {
        var measurement = ElementCanvas.Draw(Text(Lines("A", 5), Spaced), new Size(495, 66)).Measurement;

        Assert.Equal((Fit.Partial, 48.0), (measurement.Fit, measurement.Size.Height));
    }

    // Some 120 words fill about six lines of 495 pt, so the paragraph goes on at page 2's top.
    [Fact]
    public void AParagraphContinuedOnANewPageIsntIndented()
    {
        var words = string.Join(" ", Enumerable.Range(1, 120).Select(i => "w" + i));
        var pages = Pages(Text(words, Indented, orphans: 1, widows: 1), 36);

        Assert.True(pages.Count > 1);
        Assert.Equal((20.0, 0.0), (Offset(pages[0][0]), Offset(pages[1][0])));
    }

    [Fact]
    public void AParagraphStartingAPageIsIndented()
    {
        var pages = Pages(Text(Lines("A", 5), Indented, orphans: 1, widows: 1), 36);

        Assert.Equal([["A1", "A2", "A3"], ["A4", "A5"]], Texts(pages));
        Assert.Equal(20, Offset(pages[1][0]));
    }

    [Fact]
    public void TheMeasuredWidthCountsTheIndent()
    {
        var space = new Size(double.PositiveInfinity, 100);
        var plain = Text("Absatz", null).Measure(space, Page());
        var indented = Text("Absatz", Indented).Measure(space, Page());

        Assert.Equal(plain.Size.Width + 20, indented.Size.Width);
    }

    [Fact]
    public void AnIndentWiderThanTheSpaceThrows()
    {
        var text = Text("ab", new ParagraphFormat(Indent: 50));

        var error = Assert.Throws<LayoutException>(() => text.Measure(new Size(40, 100), Page()));

        Assert.Matches(@"^Page 1 > Text: a character is [\d.]+ pt wide after a first-line indent of 50 pt, and the space is 40 pt\.$", error.Message);
    }

    private static string Lines(string name, int count) => string.Join("\n", Enumerable.Range(1, count).Select(i => name + i));

    private static TextElement Text(string text, ParagraphFormat? format, int orphans = 2, int widows = 2) =>
        new([new TextRun(TextRunKind.Text, text, new TextStyle())], Base, new TextStyle(), TextAlignment.Left, Fonts, orphans, widows, format: format);

    /// <summary>The text lines drawn on each page, with each page's content <paramref name="contentHeight"/> high.</summary>
    private static List<List<CanvasCall>> Pages(Element content, double contentHeight)
    {
        var canvas = new RecordingCanvas();
        LayoutEngine.Generate([new PageSet(595, contentHeight + 100, new Margins(50, 50, 50, 50), null, null, content, null)], canvas);
        return [.. canvas.Pages.Select(page => page.Calls.Where(call => call.Kind == "TextLine").ToList())];
    }

    private static PageContext Page() => new(1, 1, isRenderPass: true);

    private static double Offset(CanvasCall call) => call.Layout!.Lines[call.LineIndex].Offset;

    private static List<List<string>> Texts(List<List<CanvasCall>> pages) => [.. pages.Select(page => page.Select(LineText).ToList())];

    private static string LineText(CanvasCall call)
    {
        var text = new StringBuilder();
        foreach (var run in call.Layout!.Lines[call.LineIndex].Runs)
        {
            foreach (var glyph in run.Glyphs)
            {
                text.Append(char.ConvertFromUtf32(glyph.CodePoint));
            }
        }

        return text.ToString();
    }
}
