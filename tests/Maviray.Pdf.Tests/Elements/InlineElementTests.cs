using Maviray.Pdf.Elements;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Text;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Elements;

// Elements set in a text's lines (spec IE-01; P3.15 plan, rulings 2 to 6), in Noto Sans at 10 pt with a line height of
// 1.2, so each line of text is 12 pt. Noto Sans Regular's x-height is 536 units of 1,000: 5.36 pt at 10 pt.
public sealed class InlineElementTests
{
    private static readonly FontRegistry Fonts = new FontRegistry()
        .Register("Noto Sans", File.ReadAllBytes(TestFonts.NotoSansPath("Regular")));

    private static readonly TextStyle Base = new TextStyle().FontSize(10).LineHeight(1.2);

    private static readonly RgbColor Red = new(1, 0, 0);

    private static readonly Size Unbounded = new(double.PositiveInfinity, double.PositiveInfinity);

    [Fact]
    public void AnElementDrawsAtItsBox()
    {
        var (_, calls) = ElementCanvas.Draw(Text("ab", Inline(Block(20, 20)), "cd"), new Size(495, 100));

        var (call, line) = Line(calls);
        var box = line.Runs.Single(run => run.Glyphs.Count == 0);
        var block = calls.Single(c => c.Kind == "Rectangle");
        Assert.Equal(call.X + box.X, block.X, 6);
        Assert.Equal(call.Y + line.Baseline, block.Y + block.Height, 6);
        Assert.Equal(box.X + 20, line.Runs[^1].X, 6);
    }

    // A line that holds a box draws its text in parts, the element between them, so a reader that follows the content
    // reads the element in its place; a line without one is drawn whole (the final review, Important 1).
    [Fact]
    public void ALineDrawsItsTextAndElementsInReadingOrder()
    {
        var (_, calls) = ElementCanvas.Draw(Text("ab", Inline(Block(20, 20)), "cd\nef"), new Size(495, 100));

        var drawn = calls.Where(c => c.Kind is "TextLine" or "Rectangle")
            .Select(c => c.Kind == "Rectangle" ? "block" : $"{c.LineIndex}:{c.FirstRun}-{c.EndRun}")
            .ToList();
        Assert.Equal(new[] { "0:0-1", "block", $"0:2-{int.MaxValue}", $"1:0-{int.MaxValue}" }, drawn);
    }

    // An element is measured at an infinite width for its own, then at that width, which the line has room for. Before it is
    // drawn, it is asked whether it fits in the size that it measured (#285).
    [Fact]
    public void AnElementIsMeasuredUnboundedThenAtItsOwnWidth()
    {
        var probe = new MeasureProbe("Probe", 10, 10);

        _ = ElementCanvas.Draw(Text("ab", Inline(probe), "cd"), new Size(200, 100));

        Assert.Equal(new Size(10, 10), probe.Spaces[^1]);
        Assert.True(probe.Spaces.Count > 2);
        Assert.All(probe.Spaces.SkipLast(1).Chunk(2), pair => Assert.Equal(new[] { Unbounded, new Size(10, double.PositiveInfinity) }, pair));
    }

    // An image without a size is its own, 48 by 32 pt, as in a Row's Auto item, not the text's width (the final review,
    // minor 2).
    [Fact]
    public void AnImageTakesItsOwnSize()
    {
        var (_, calls) = ElementCanvas.Draw(Text("ab ", Inline(Image(48, 32)), " cd"), new Size(200, 100));

        _ = Line(calls);
        var image = calls.Single(c => c.Kind == "Image");
        Assert.Equal((48.0, 32.0), (image.Width, image.Height));
    }

    // Its own width, 400 pt, is wider than the text: it is measured at the text's 200, and its height follows.
    [Fact]
    public void AnImageWiderThanTheTextShrinksToIt()
    {
        var (_, calls) = ElementCanvas.Draw(Text(Inline(Image(400, 100))), new Size(200, 100));

        var image = calls.Single(c => c.Kind == "Image");
        Assert.Equal((200.0, 50.0), (image.Width, image.Height));
    }

    // The first line is 180 pt after its indent, the text's narrowest: the image is measured at that, where at the text's
    // width it was too wide for the line and threw (the final review, minor 2).
    [Fact]
    public void AnImageAtAnIndentedParagraphsStartShrinksToItsLine()
    {
        var (_, calls) = ElementCanvas.Draw(Text(new ParagraphFormat(Indent: 20), 2, 2, Inline(Image(400, 100)), " ab"), new Size(200, 100));

        var image = calls.Single(c => c.Kind == "Image");
        Assert.Equal((180.0, 45.0), (image.Width, image.Height));
    }

    // A block of a fixed 190 pt can't fit the first line's 180 in full, so it is measured at the text's width, and takes
    // the second line, which has no indent.
    [Fact]
    public void AFixedElementTooWideForTheFirstLineTakesTheNext()
    {
        var (_, calls) = ElementCanvas.Draw(Text(new ParagraphFormat(Indent: 20), 2, 2, "ab ", Inline(Block(190, 10))), new Size(200, 100));

        var drawn = calls.Where(c => c.Kind is "TextLine" or "Rectangle").Select(c => c.Kind == "Rectangle" ? $"block {c.Width}" : $"line {c.LineIndex}");
        Assert.Equal(new[] { "line 0", "block 190", "line 1" }, drawn);
    }

    [Fact]
    public void AnElementThatDoesntFitInFullThrows()
    {
        var error = Assert.Throws<LayoutException>(() => ElementCanvas.Draw(Text("ab", Inline(new PageBreak())), new Size(200, 100)));

        Assert.Equal($"Page 1 > Text > Inline 1 > PageBreak: {MustFit} The space is {LayoutErrors.Size(new Size(200, double.PositiveInfinity))}.", error.Message);
    }

    [Fact]
    public void AnElementWiderThanTheTextThrows()
    {
        var error = Assert.Throws<LayoutException>(() => ElementCanvas.Draw(Text("ab", Inline(Block(250, 10))), new Size(200, 100)));

        Assert.Equal(
            $"Page 1 > Text > Inline 1 > Block: {MustFit} The space is {LayoutErrors.Size(new Size(200, double.PositiveInfinity))}, and it needs {LayoutErrors.Size(new Size(250, 10))}.",
            error.Message);
    }

    [Fact]
    public void AnElementsPathRunsThroughItsText()
    {
        var second = Block(10, 10);

        _ = Text("a", Inline(Block(10, 10)), "b", Inline(second));

        Assert.Equal("Text > Inline 2 > Block", second.Path);
    }

    // The block fits the text's width, but not the first line after its indent.
    [Fact]
    public void AnElementOverflowingAnIndentThrows()
    {
        var text = Text(new ParagraphFormat(Indent: 20), 2, 2, Inline(Block(190, 10)));

        var error = Assert.Throws<LayoutException>(() => ElementCanvas.Draw(text, new Size(200, 100)));

        Assert.Equal("Page 1 > Text: Inline 1 is 190 pt wide after a first-line indent of 20 pt, and the space is 200 pt.", error.Message);
    }

    // Three lines fit a page 36 high, so A4 and A5 go on to page 2, and the probe with A5.
    [Fact]
    public void ALineTakesItsElementsToTheNextPage()
    {
        var probe = new PageProbe("Probe", _ => 5);

        _ = Pages(Text(null, 1, 1, "A1\nA2\nA3\nA4\nA5", Inline(probe)), 36);

        Assert.Equal([2], probe.Shown.Where(shown => shown.Render).Select(shown => shown.Number));
    }

    // The inline text shows its page's number, so on page 10 it is a digit wider than on page 9, and so is the text.
    [Fact]
    public void EachPageSizesItsElements()
    {
        var inner = Text(new TextRun(TextRunKind.PageNumber, "", new TextStyle()));
        var text = Text("p", Inline(inner), "q");
        var infinite = new Size(double.PositiveInfinity, 100);

        var outer9 = text.Measure(infinite, Page(9)).Size.Width;
        var outer10 = text.Measure(infinite, Page(10)).Size.Width;

        var digits = Text(new TextRun(TextRunKind.PageNumber, "", new TextStyle()));
        var inner10 = digits.Measure(infinite, Page(10)).Size.Width;
        var gain = inner10 - digits.Measure(infinite, Page(9)).Size.Width;
        Assert.True(gain > 0);
        Assert.Equal(gain, outer10 - outer9, 6);

        var canvas = new RecordingCanvas();
        canvas.BeginPage(595, 842);
        _ = text.Measure(new Size(495, 100), Page(10));
        _ = text.Draw(new Size(495, 100), canvas, Page(10));
        canvas.EndPage();
        var line = canvas.Pages[0].Calls.First(call => call.Kind == "TextLine" && call.Layout!.Source.Source.Spans.Count == 3);
        var runs = line.Layout!.Lines[line.LineIndex].Runs;
        Assert.Equal(runs.Single(run => run.Glyphs.Count == 0).X + inner10, runs[^1].X, 6);
    }

    [Fact]
    public void ATextWithElementsKeepsTheContract() =>
        ElementContract.Check(
            () => Text(null, 2, 2, "A1 ", Inline(Block(10, 10)), "\nA2\nA3 ", Inline(Block(10, 10)), "\nA4\nA5 ", Inline(Block(10, 10)), "\nA6"),
            new Size(495, 48),
            new Size(495, 36),
            new Size(200, 100));

    [Fact]
    public void ShowsPageCountAsksItsElements()
    {
        Assert.True(Text("a", Inline(new PageCountBlock("Count", _ => 5))).ShowsPageCount);
        Assert.False(Text("a", Inline(new PageCountBlock("Count", _ => 5, showsPageCount: false))).ShowsPageCount);
    }

    // Ruling 3: a Middle box's x-height is the span's before it, ab's at 20 pt, 10.72 pt: its top is 7.36 above the baseline.
    [Fact]
    public void AMiddleBoxTakesTheSpanBeforeIt()
    {
        var text = Text(Run("ab", new TextStyle().FontSize(20)), Inline(Block(10, 4), InlineAlignment.Middle), Run("cd", new TextStyle()));

        Assert.Equal((10.72 / 2) + 2, TopAboveBaseline(text), 6);
    }

    [Fact]
    public void AFirstBoxTakesTheTextsFirstSpan()
    {
        var text = Text(Inline(Block(10, 4), InlineAlignment.Middle), Run("ab", new TextStyle().FontSize(20)));

        Assert.Equal((10.72 / 2) + 2, TopAboveBaseline(text), 6);
    }

    // Review Focus 4: the superscript's glyphs are smaller, but the box takes the x-height at its size, 10 pt.
    [Fact]
    public void ASuperscriptBeforeAMiddleBoxGivesItsXHeightAtItsSize()
    {
        var text = Text(Run("ab", new TextStyle().Superscript()), Inline(Block(10, 4), InlineAlignment.Middle));

        Assert.Equal((5.36 / 2) + 2, TopAboveBaseline(text), 6);
    }

    // Review Focus 5: with no span, the box takes the text's own style, Noto Sans at 10 pt.
    [Fact]
    public void ATextOfElementsOnlyTakesItsOwnStyle()
    {
        var text = Text(Inline(Block(10, 4), InlineAlignment.Middle));

        Assert.Equal(10, text.Measure(new Size(495, 100), Page(1)).Size.Width, 6);
        Assert.Equal((5.36 / 2) + 2, TopAboveBaseline(text), 6);
    }

    // Review Focus 1: a Row measures an Auto item at an infinite width, then at the width it gave, which must give the
    // same lines: the inline text, measured at that width, keeps its one line.
    [Fact]
    public void AnAutoItemsTextKeepsItsLines()
    {
        var text = Text("ab ", Inline(Text("xx yy")), " cd");
        var natural = text.Measure(new Size(double.PositiveInfinity, 100), Page(1));

        var measured = text.Measure(new Size(natural.Size.Width, 100), Page(1));

        Assert.Equal((Fit.Full, natural.Size), (measured.Fit, measured.Size));
        Assert.Single(text.LayoutAt(new Size(natural.Size.Width, 100), Page(1)).Lines);
    }

    // The same for an image without a size: at the width the Row gave, it keeps its own size, so it keeps its line, where
    // it filled that width and took a line of its own (the final review, minor 2).
    [Fact]
    public void AnAutoItemsImageKeepsItsLine()
    {
        var text = Text("ab ", Inline(Image(48, 32)), " cd");
        var natural = text.Measure(new Size(double.PositiveInfinity, 100), Page(1));

        var measured = text.Measure(new Size(natural.Size.Width, 100), Page(1));

        Assert.Equal((Fit.Full, natural.Size), (measured.Fit, measured.Size));
        Assert.Single(text.LayoutAt(new Size(natural.Size.Width, 100), Page(1)).Lines);
    }

    // Review Focus 2: a header is drawn and reset on every page, and draws its elements each time. The inline text's
    // cursor is at its end once drawn, so only its reset draws it again.
    [Fact]
    public void AHeadersElementsDrawOnEveryPage()
    {
        var probe = new PageProbe("Probe", _ => 5);
        var note = Text("note");
        var content = new Column([Block(10, 600), Block(10, 600), Block(10, 600)], 0);
        var canvas = new RecordingCanvas();

        LayoutEngine.Generate([new PageSet(595, 842, new Margins(50, 50, 50, 50), null, Text("Head ", Inline(probe), Inline(note)), content, null)], canvas);

        Assert.Equal([1, 2, 3], probe.Shown.Where(shown => shown.Render).Select(shown => shown.Number));
        Assert.All(canvas.Pages, page => Assert.Single(page.Calls, call => call.Kind == "TextLine" && call.Layout!.Source.Source.Spans.Count == 1));
    }

    // Review Focus 3: the probe is on A2's line, which the limit drops.
    [Fact]
    public void AnElementInDroppedTextIsNeverDrawn()
    {
        var probe = new PageProbe("Probe", _ => 5);

        _ = Pages(Text(new ParagraphFormat(MaxLines: 1), 2, 2, "A1\nA2", Inline(probe)), 200);

        Assert.Empty(probe.Shown);
    }

    private const string MustFit = "an inline element must fit in full, because it is set in a line whole.";

    private static FixedBlock Block(double width, double height) => new("Block", width, height, Red);

    /// <summary>An image without a size, <paramref name="width"/> by <paramref name="height"/> pixels at 72 dpi, so as many points.</summary>
    private static ImageElement Image(int width, int height) =>
        new(RasterImage.Read(new TestJpegBuilder().Jfif(1, 72, 72).Tables().Frame(width, height).Scan(1).End().Build()), ImageFit.Width);

    private static TextInline Inline(Element element, InlineAlignment alignment = InlineAlignment.Baseline) => new(element, alignment);

    private static TextRun Run(string text, TextStyle style) => new(TextRunKind.Text, text, style);

    private static TextElement Text(params object[] parts) => Text(null, 2, 2, parts);

    /// <summary>A text of <paramref name="parts"/>: strings and runs are its spans, and each inline its element, in order.</summary>
    private static TextElement Text(ParagraphFormat? format, int orphans, int widows, params object[] parts)
    {
        var runs = new List<TextRun>();
        var inlines = new List<TextInline>();
        foreach (var part in parts)
        {
            switch (part)
            {
                case string text:
                    runs.Add(Run(text, new TextStyle()));
                    break;
                case TextRun run:
                    runs.Add(run);
                    break;
                case TextInline inline:
                    runs.Add(new TextRun(TextRunKind.Inline, "", new TextStyle()));
                    inlines.Add(inline);
                    break;
                default:
                    throw new ArgumentException("A part is a string, a run or an inline.", nameof(parts));
            }
        }

        return new TextElement(runs, Base, new TextStyle(), TextAlignment.Left, Fonts, orphans, widows, format: format, inlines: inlines);
    }

    private static PageContext Page(int number) => new(number, number, isRenderPass: true);

    // The one line of calls; a line that holds a box is drawn in parts, so its first part is taken.
    private static (CanvasCall Call, TextLine Line) Line(List<CanvasCall> calls)
    {
        var lines = calls.Where(c => c.Kind == "TextLine").ToList();
        Assert.All(lines, c => Assert.Equal(0, c.LineIndex));
        var call = lines[0];
        return (call, call.Layout!.Lines[call.LineIndex]);
    }

    /// <summary>How far above its line's baseline the one block of <paramref name="text"/> has its top.</summary>
    private static double TopAboveBaseline(TextElement text)
    {
        var (_, calls) = ElementCanvas.Draw(text, new Size(495, 100));
        var (call, line) = Line(calls);
        return call.Y + line.Baseline - calls.Single(c => c.Kind == "Rectangle").Y;
    }

    /// <summary>What each page draws, with each page's content <paramref name="contentHeight"/> high.</summary>
    private static List<List<CanvasCall>> Pages(Element content, double contentHeight)
    {
        var canvas = new RecordingCanvas();
        LayoutEngine.Generate([new PageSet(595, contentHeight + 100, new Margins(50, 50, 50, 50), null, null, content, null)], canvas);
        return [.. canvas.Pages.Select(page => page.Calls)];
    }
}
