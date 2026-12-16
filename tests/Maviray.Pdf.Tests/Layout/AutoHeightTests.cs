using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Layout;

// Pages as tall as their content (PG-02), on the recording canvas. The set is 595 x 842 with margins of 50, and a header
// and a footer of 10, so the content has at most 722, and a page is 50 + 10 + its content + 10 + 50.
public sealed class AutoHeightTests
{
    private const double Width = 595;
    private const double Height = 842;

    private static readonly Margins Margins = new(50, 50, 50, 50);
    private static readonly Margins NoMargins = new(0, 0, 0, 0);
    private static readonly RgbColor Black = new(0, 0, 0);
    private static readonly RgbColor Grey = new(0.9, 0.9, 0.9);
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly RgbColor Red = new(1, 0, 0);

    [Fact]
    public void APageIsAsTallAsWhatItHolds()
    {
        var canvas = new RecordingCanvas();

        LayoutEngine.Generate([Auto(Blocks(3))], canvas);

        var page = Assert.Single(canvas.Pages);
        Assert.Equal((595.0, 420.0), (page.Width, page.Height));
        Assert.Equal([(50.0, 50.0), (50.0, 360.0)], page.Calls.Where(call => call.Color == Grey).Select(call => (call.X, call.Y)));
    }

    [Fact]
    public void ContentPastTheMaximumGoesOnToAShorterPage()
    {
        var canvas = new RecordingCanvas();

        LayoutEngine.Generate([Auto(Blocks(10))], canvas);

        Assert.Equal([820.0, 420.0], canvas.Pages.Select(page => page.Height));
        for (var page = 0; page < 2; page++)
        {
            var calls = canvas.Pages[page].Calls;
            var expected = Enumerable.Range(0, page == 0 ? 7 : 3).Select(k => (50.0, 60.0 + (100.0 * k)));
            Assert.Equal(expected, calls.Where(call => call.Color == Blue).Select(call => (call.X, call.Y)));
        }

        Assert.Equal((50.0, 760.0), Footer(canvas.Pages[0]));
        Assert.Equal((50.0, 360.0), Footer(canvas.Pages[1]));
    }

    [Fact]
    public void ABlockThatMovesOnWholeLeavesAShortPage()
    {
        var canvas = new RecordingCanvas();
        var blocks = new TestStack("Stack", Enumerable.Range(1, 3).Select(i => new FixedBlock($"Block {i}", 200, 300, Blue)));

        LayoutEngine.Generate([Auto(blocks)], canvas);

        Assert.Equal([720.0, 420.0], canvas.Pages.Select(page => page.Height));
    }

    [Fact]
    public void APageBreakMakesTwoShortPages()
    {
        var canvas = new RecordingCanvas();
        var content = new Column([new FixedBlock("First", 200, 100, Blue), new PageBreak(), new FixedBlock("Second", 200, 100, Blue)], 0);

        LayoutEngine.Generate([Auto(content)], canvas);

        Assert.Equal([220.0, 220.0], canvas.Pages.Select(page => page.Height));
    }

    [Fact]
    public void ContentThatTakesAllItsHeightMakesTheTallestPage()
    {
        var canvas = new RecordingCanvas();

        LayoutEngine.Generate([Auto(new FillingBlock("Fill", 200, Blue))], canvas);

        var page = Assert.Single(canvas.Pages);
        Assert.Equal(842.0, page.Height);
        Assert.Equal(new CanvasCall("Rectangle", 50, 60, 495, 722, Blue), page.Calls.Single(call => call.Color == Blue));
    }

    // The content is drawn in the height it measured (PG-02), so what stretches to its space stops at the content.
    [Fact]
    public void AStretchingChildIsDrawnInTheContentsHeight()
    {
        var canvas = new RecordingCanvas();

        LayoutEngine.Generate([Auto(new SpaceProbe("Probe", 100, 200, Blue))], canvas);

        var page = Assert.Single(canvas.Pages);
        Assert.Equal(320.0, page.Height);
        Assert.Equal(new CanvasCall("Rectangle", 50, 60, 495, 200, Blue), page.Calls.Single(call => call.Color == Blue));
    }

    // 722 holds 103 lines of 7, so 250 lines take 103, 103 and 44.
    [Fact]
    public void ASplitLosesAndRepeatsNothing()
    {
        var canvas = new RecordingCanvas();

        LayoutEngine.Generate([Auto(new SplittingBlock("Lines", 200, 7, 250, Blue))], canvas);

        Assert.Equal([841.0, 841.0, 428.0], canvas.Pages.Select(page => page.Height));
        int[] lines = [103, 103, 44];
        for (var page = 0; page < 3; page++)
        {
            var expected = Enumerable.Range(0, lines[page]).Select(k => 60.0 + (7.0 * k));
            Assert.Equal(expected, canvas.Pages[page].Calls.Where(call => call.Color == Blue).Select(call => call.Y));
        }

        Assert.Equal(250, canvas.Pages.Sum(page => page.Calls.Count(call => call.Color == Blue)));
    }

    [Fact]
    public void APageIsAtLeast3PointsTall()
    {
        var canvas = new RecordingCanvas();

        LayoutEngine.Generate([new PageSet(Width, Height, NoMargins, null, null, new Column([], 0), null, autoHeight: true)], canvas);

        Assert.Equal(3.0, Assert.Single(canvas.Pages).Height);
    }

    // A set lower than 3 points keeps its height: no page is taller than its set (P3.20 plan, ruling 3).
    [Fact]
    public void ASetLowerThan3PointsKeepsItsHeight()
    {
        var canvas = new RecordingCanvas();

        LayoutEngine.Generate([new PageSet(Width, 2, NoMargins, null, null, new Column([], 0), null, autoHeight: true)], canvas);

        Assert.Equal(2.0, Assert.Single(canvas.Pages).Height);
    }

    [Fact]
    public void TheLayersAreMeasuredAtThePagesOwnSize()
    {
        var canvas = new RecordingCanvas();

        LayoutEngine.Generate([Auto(Blocks(3), foreground: new SpaceProbe("Front", 10, 10, Red))], canvas);

        Assert.Equal(new CanvasCall("Rectangle", 0, 0, 595, 420, Red), Assert.Single(canvas.Pages).Calls[^1]);
    }

    // A layer that doesn't fit the page the content makes grows it, to the height it takes on a page of the maximum
    // height (PG-02, as amended in P3.20's review). The footer stays at the page's foot.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALayerTallerThanTheContentGrowsThePage(bool foreground)
    {
        var canvas = new RecordingCanvas();
        var mark = new FixedBlock("Mark", 595, 500, Red);

        LayoutEngine.Generate([foreground ? Auto(Blocks(3), foreground: mark) : Auto(Blocks(3), background: mark)], canvas);

        var page = Assert.Single(canvas.Pages);
        Assert.Equal(500.0, page.Height);
        Assert.Equal(new CanvasCall("Rectangle", 0, 0, 595, 500, Red), page.Calls.Single(call => call.Color == Red));
        Assert.Equal((50.0, 440.0), Footer(page));
    }

    // A layer that fits the page the content makes leaves it as it is, even one that takes all the height it is given.
    [Fact]
    public void ALayerThatFillsItsSpaceDoesntGrowThePage()
    {
        var canvas = new RecordingCanvas();

        LayoutEngine.Generate([Auto(Blocks(3), background: new FillingBlock("Fill", 595, Red))], canvas);

        var page = Assert.Single(canvas.Pages);
        Assert.Equal(420.0, page.Height);
        Assert.Equal(new CanvasCall("Rectangle", 0, 0, 595, 420, Red), page.Calls.Single(call => call.Color == Red));
    }

    [Fact]
    public void ALayerThatDoesntFitTheMaximumNamesIt()
    {
        var error = Assert.Throws<LayoutException>(
            () => LayoutEngine.Generate([Auto(Blocks(3), background: new FixedBlock("Tall", 595, 900, Black))], new RecordingCanvas()));

        Assert.Equal("Page 1 > Background > Tall", error.ElementPath);
        Assert.Equal(
            "Page 1 > Background > Tall: the background layer must fit in full, because it repeats on every page. The space is 595 \u00D7 842 pt, and it needs 595 \u00D7 900 pt.",
            error.Message);
    }

    [Fact]
    public void AutoHeightAddsNoPass()
    {
        var probe = new PageCountBlock("Probe", _ => 10, showsPageCount: false);

        LayoutEngine.Generate([Auto(Blocks(10), footer: probe)], new RecordingCanvas());

        Assert.Equal([(1, 1, true), (2, 2, true)], probe.Shown);
    }

    [Fact]
    public void WithoutAutoHeightEveryPageIsTheSetsHeight()
    {
        var canvas = new RecordingCanvas();

        LayoutEngine.Generate([new PageSet(Width, Height, Margins, null, Head(), Blocks(10), Foot(), autoHeight: false)], canvas);

        Assert.Equal([842.0, 842.0], canvas.Pages.Select(page => page.Height));
    }

    private static (double X, double Y) Footer(RecordedPage page) =>
        page.Calls.Where(call => call.Color == Grey).Select(call => (call.X, call.Y)).Last();

    private static PageSet Auto(Element content, Element? footer = null, Element? background = null, Element? foreground = null) =>
        new(Width, Height, Margins, null, Head(), content, footer ?? Foot(), backgroundLayer: background, foregroundLayer: foreground, autoHeight: true);

    private static FixedBlock Head() => new("Head", 495, 10, Grey);

    private static FixedBlock Foot() => new("Foot", 495, 10, Grey);

    private static TestStack Blocks(int count) =>
        new("Stack", Enumerable.Range(1, count).Select(i => new FixedBlock($"Block {i}", 200, 100, Blue)));
}
