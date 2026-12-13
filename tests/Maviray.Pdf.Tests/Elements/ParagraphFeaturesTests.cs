using System.Text;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Text;

namespace Maviray.Pdf.Tests.Elements;

// A text's paragraph features on pages (spec PA-01, PA-02; P3.14 plan, rulings 3 to 5), in Noto Sans at 10 pt with a
// line height of 1.2, so each line is 12 pt. The texts are built from line feeds, so each line is a paragraph. Test
// Font has neither U+2026 nor a full stop, and its A is 0.6 em.
public sealed class ParagraphFeaturesTests
{
    private static readonly FontRegistry Fonts = new FontRegistry()
        .Register("Noto Sans", File.ReadAllBytes(TestFonts.NotoSansPath("Regular")))
        .Register("Test Font", new TestFontBuilder().Build());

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

    // A1 to A9 are cut to five lines, A5 ending in the ellipsis. Four fit page 1, and the widow rule, counting the five,
    // carries two to page 2.
    [Fact]
    public void TheLimitCountsLinesOverPages()
    {
        var pages = Pages(Text(Lines("A", 9), new ParagraphFormat(MaxLines: 5)), 48);

        Assert.Equal([["A1", "A2", "A3"], ["A4", "A5\u2026"]], Texts(pages));
    }

    [Fact]
    public void ALimitedTextKeepsTheContract() =>
        ElementContract.Check(() => Text(Lines("A", 9), new ParagraphFormat(MaxLines: 5)), new Size(495, 48), new Size(495, 36), new Size(495, 24));

    // A pass that reaches page 2's cursor after three lines, where the pass before reached it after two, keeps only one
    // more line: the fill the pass before made at page 2's width, with two left, isn't used again.
    [Fact]
    public void ALaterPassCountsItsOwnLines()
    {
        var text = Text("aaaa bbbb\ncc\ndd\nee\nff", new ParagraphFormat(MaxLines: 4), orphans: 1, widows: 1);
        var page = Page();

        Assert.Equal(["aaaa bbbb", "cc"], DrawnLines(text, new Size(495, 24), page));
        Assert.Equal(["dd", "ee\u2026"], DrawnLines(text, new Size(495, 100), page));
        text.Reset();
        Assert.Equal(["aaaa", "bbbb", "cc"], DrawnLines(text, new Size(30, 36), page));
        Assert.Equal(["dd\u2026"], DrawnLines(text, new Size(495, 100), page));
    }

    // Pass 1 measures the rest from cc at an infinite width after two lines, with one left; pass 2 reaches cc after one
    // line, with two left, and fills again rather than use that fill (P3.14's final review).
    [Fact]
    public void AFillIsntReusedUnderAnotherLimit()
    {
        var text = Text("aaaa bbbb\ncc\ndd\nee", new ParagraphFormat(MaxLines: 3), orphans: 1, widows: 1);
        var page = Page();
        var endless = new Size(double.PositiveInfinity, 100);

        Assert.Equal(["aaaa", "bbbb"], DrawnLines(text, new Size(30, 24), page));
        _ = text.Measure(endless, page);
        text.Reset();
        Assert.Equal(["aaaa bbbb"], DrawnLines(text, new Size(495, 12), page));
        Assert.Equal(["cc", "dd\u2026"], DrawnLines(text, endless, page));
    }

    // At 100 pt, W fits 150 pt alone, but not with the ellipsis after it.
    [Fact]
    public void ACharacterAndTheEllipsisWiderThanTheSpaceThrow()
    {
        var text = new TextElement([new TextRun(TextRunKind.Text, "W W", new TextStyle())], new TextStyle().FontSize(100), new TextStyle(), TextAlignment.Left, Fonts, format: new ParagraphFormat(MaxLines: 1));

        var error = Assert.Throws<LayoutException>(() => text.Measure(new Size(150, 500), Page()));

        Assert.Matches(@"^Page 1 > Text: a character and the ellipsis after it are [\d.]+ pt wide and the space is 150 pt\.$", error.Message);
    }

    // At 100 pt, W is wider than 50 pt. Only blank lines follow it, which are dropped without an ellipsis, so the
    // message names none.
    [Fact]
    public void ACharacterBeforeDroppedBlankLinesThrowsAlone()
    {
        var text = new TextElement([new TextRun(TextRunKind.Text, "W\n\n", new TextStyle())], new TextStyle().FontSize(100), new TextStyle(), TextAlignment.Left, Fonts, format: new ParagraphFormat(MaxLines: 1));

        var error = Assert.Throws<LayoutException>(() => text.Measure(new Size(50, 500), Page()));

        Assert.Matches(@"^Page 1 > Text: a character is [\d.]+ pt wide and the space is 50 pt\.$", error.Message);
    }

    // A blank line, then text: the limit's line holds no character, only the ellipsis, wider than 20 pt at 100 pt.
    [Fact]
    public void AnEllipsisAloneWiderThanTheSpaceSaysSo()
    {
        var text = new TextElement([new TextRun(TextRunKind.Text, "\nab", new TextStyle())], new TextStyle().FontSize(100), new TextStyle(), TextAlignment.Left, Fonts, format: new ParagraphFormat(MaxLines: 1));

        var error = Assert.Throws<LayoutException>(() => text.Measure(new Size(20, 500), Page()));

        Assert.Matches(@"^Page 1 > Text: the ellipsis is [\d.]+ pt wide and the space is 20 pt\.$", error.Message);
    }

    // A blank first line holds nothing, so only its indent is wider than the space.
    [Fact]
    public void AnIndentAloneWiderThanTheSpaceSaysSo()
    {
        var text = Text("\nab", new ParagraphFormat(Indent: 50));

        var error = Assert.Throws<LayoutException>(() => text.Measure(new Size(40, 100), Page()));

        Assert.Equal("Page 1 > Text: the first-line indent is 50 pt and the space is 40 pt.", error.Message);
    }

    // At 100 pt, A is 60 pt, and Test Font has no ellipsis for the message to name.
    [Fact]
    public void ACharacterWithoutAnEllipsisThrowsAlone()
    {
        var text = new TextElement([new TextRun(TextRunKind.Text, "A\nB", new TextStyle())], new TextStyle().FontFamily("Test Font").FontSize(100), new TextStyle(), TextAlignment.Left, Fonts, format: new ParagraphFormat(MaxLines: 1));

        var error = Assert.Throws<LayoutException>(() => text.Measure(new Size(40, 500), Page()));

        Assert.Equal("Page 1 > Text: a character is 60 pt wide and the space is 40 pt.", error.Message);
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

    /// <summary>The lines <paramref name="text"/> draws at <paramref name="space"/>, on a page of its own.</summary>
    private static List<string> DrawnLines(TextElement text, Size space, PageContext page)
    {
        var canvas = new RecordingCanvas();
        canvas.BeginPage(595, 842);
        _ = text.Measure(space, page);
        _ = text.Draw(space, canvas, page);
        canvas.EndPage();
        return [.. canvas.Pages[0].Calls.Where(call => call.Kind == "TextLine").Select(LineText)];
    }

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
