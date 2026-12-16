using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Text;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Elements;

// Wrap on its own (spec FL-02; P3.22 plan, rulings 1 to 7), drawn once in a space of 500 x 120 unless a test says
// otherwise. A wrap is Left and Top, with no spacing, unless a test says otherwise, and its blocks are Blue.
public sealed class WrapTests
{
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly RgbColor Red = new(1, 0, 0);
    private static readonly Size Space = new(500, 120);

    [Fact]
    public void ItemsFillALineThenTheNext()
    {
        var (measurement, calls) = ElementCanvas.Draw(Make(Blocks(5, 150, 20), 10, 5), Space);

        Assert.Equal((Fit.Full, new Size(500, 45)), (measurement.Fit, measurement.Size));
        AssertPlaces([(0, 0), (160, 0), (320, 0), (0, 25), (160, 25)], calls);
    }

    [Fact]
    public void AnItemThatJustFitsStaysOnTheLine()
    {
        var (measurement, calls) = ElementCanvas.Draw(Make(Blocks(3, 160, 20), 10), Space);

        Assert.Equal((Fit.Full, new Size(500, 20)), (measurement.Fit, measurement.Size));
        AssertPlaces([(0, 0), (170, 0), (340, 0)], calls);
    }

    // The third block would end at 499 without its spacing, and ends at 509 with it.
    [Fact]
    public void AnItemThatMissesByItsSpacingStartsTheNextLine()
    {
        var (measurement, calls) = ElementCanvas.Draw(Make(Blocks(3, 163, 20), 10), Space);

        Assert.Equal((Fit.Full, new Size(500, 40)), (measurement.Fit, measurement.Size));
        AssertPlaces([(0, 0), (173, 0), (0, 20)], calls);
    }

    [Theory]
    [InlineData("Left", new[] { 0.0, 160, 320, 0, 160 })]
    [InlineData("Center", new[] { 15.0, 175, 335, 95, 255 })]
    [InlineData("Right", new[] { 30.0, 190, 350, 190, 350 })]
    public void EachLineIsAligned(string alignment, double[] lefts)
    {
        var wrap = Make(Blocks(5, 150, 20), 10, 5, Enum.Parse<TextAlignment>(alignment));

        var (_, calls) = ElementCanvas.Draw(wrap, Space);

        AssertPlaces(lefts.Zip(new[] { 0.0, 0, 0, 25, 25 }), calls);
    }

    [Fact]
    public void JustifySpreadsEveryLineButTheLast()
    {
        var (_, calls) = ElementCanvas.Draw(Make(Blocks(5, 150, 20), 10, 5, TextAlignment.Justify), Space);

        AssertPlaces([(0, 0), (175, 0), (350, 0), (0, 25), (160, 25)], calls);
    }

    [Fact]
    public void AJustifiedLineOfOneItemIsAlignedLeft()
    {
        var wrap = Make([Block("A", 400, 20), Block("B", 300, 20), Block("C", 100, 20)], 10, 0, TextAlignment.Justify);

        var (_, calls) = ElementCanvas.Draw(wrap, Space);

        AssertPlaces([(0, 0), (0, 20), (310, 20)], calls);
    }

    [Theory]
    [InlineData("Top", new[] { 0.0, 0, 0 })]
    [InlineData("Middle", new[] { 10.0, 0, 5 })]
    [InlineData("Bottom", new[] { 20.0, 0, 10 })]
    public void EachItemIsPlacedInItsLinesHeight(string alignment, double[] tops)
    {
        var wrap = Make(
            [Block("A", 100, 10), Block("B", 100, 30), Block("C", 100, 20)],
            10,
            0,
            TextAlignment.Left,
            Enum.Parse<VerticalAlignment>(alignment));

        var (measurement, calls) = ElementCanvas.Draw(wrap, Space);

        Assert.Equal((Fit.Full, new Size(500, 30)), (measurement.Fit, measurement.Size));
        AssertPlaces(new[] { 0.0, 110, 220 }.Zip(tops), calls);
    }

    [Theory]
    [InlineData("Left")]
    [InlineData("Right")]
    public void AnUnboundedWidthKeepsOneLine(string alignment)
    {
        var wrap = Make(Blocks(5, 150, 20), 10, 0, Enum.Parse<TextAlignment>(alignment));

        var (measurement, calls) = ElementCanvas.Draw(wrap, new Size(double.PositiveInfinity, 120));

        Assert.Equal((Fit.Full, new Size(790, 20)), (measurement.Fit, measurement.Size));
        AssertPlaces([(0, 0), (160, 0), (320, 0), (480, 0), (640, 0)], calls);
    }

    [Fact]
    public void AnItemIsMeasuredAsAnInlineElementIs()
    {
        var probe = new MeasureProbe("Probe", 80, 10);

        _ = Make([probe]).Measure(Space, Page());

        Assert.Equal([new Size(double.PositiveInfinity, double.PositiveInfinity), new Size(80, double.PositiveInfinity)], probe.Spaces);
    }

    [Fact]
    public void AnItemThatDoesntFitInFullThrows()
    {
        var wrap = Make([Block("A", 100, 10), Block("Wide", 300, 10)]);

        var error = Assert.Throws<LayoutException>(() => ElementCanvas.Draw(wrap, new Size(120, 120)));

        Assert.Equal(
            "Page 1 > Wrap > Item 2 > Wide: an item of a wrap must fit in full, because it is set in a line whole. The space is 120 \u00D7 \u221E pt, and it needs 300 \u00D7 10 pt.",
            error.Message);
    }

    [Fact]
    public void AnItemThatSplitsThrows()
    {
        var error = Assert.Throws<LayoutException>(() => ElementCanvas.Draw(Make([new PageBreak()]), Space));

        Assert.Equal(
            "Page 1 > Wrap > Item 1 > PageBreak: an item of a wrap must fit in full, because it is set in a line whole. The space is 500 \u00D7 \u221E pt.",
            error.Message);
    }

    [Fact]
    public void AnItemWithNoWidthTakesNoSpacing()
    {
        var (measurement, calls) = ElementCanvas.Draw(Make([Block("A", 100, 20), new Column([], 0), Block("B", 100, 20)], 10), Space);

        Assert.Equal((Fit.Full, new Size(500, 20)), (measurement.Fit, measurement.Size));
        AssertPlaces([(0, 0), (110, 0)], calls);
    }

    [Fact]
    public void JustifySpreadsOnlyBetweenItemsWithWidth()
    {
        var wrap = Make(
            [Block("A", 100, 20), new Column([], 0), Block("B", 100, 20), Block("C", 100, 20), Block("D", 400, 20)],
            10,
            0,
            TextAlignment.Justify);

        var (_, calls) = ElementCanvas.Draw(wrap, Space);

        AssertPlaces([(0, 0), (200, 0), (400, 0), (0, 20)], calls);
    }

    [Fact]
    public void AnItemWithNoWidthRaisesItsLine()
    {
        var wrap = Make([Block("A", 100, 20), new FixedBlock("Strut", 0, 30, Red), Block("B", 100, 20)], 10);

        var (measurement, calls) = ElementCanvas.Draw(wrap, Space);

        Assert.Equal((Fit.Full, new Size(500, 30)), (measurement.Fit, measurement.Size));
        AssertPlaces([(0, 0), (110, 0)], calls);
    }

    [Fact]
    public void ALineWithNoHeightTakesNoSpacing()
    {
        var wrap = Make([Block("A", 400, 20), new FixedBlock("Flat", 300, 0, Red), Block("B", 400, 20)], 10, 10);

        var (measurement, calls) = ElementCanvas.Draw(wrap, Space);

        Assert.Equal((Fit.Full, new Size(500, 50)), (measurement.Fit, measurement.Size));
        AssertPlaces([(0, 0), (0, 30)], calls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ALineWithNoHeightAtEitherEndTakesNoSpacing(bool first)
    {
        var flat = new FixedBlock("Flat", 300, 0, Red);
        Element[] items = first ? [flat, Block("A", 400, 20)] : [Block("A", 400, 20), flat];

        var (measurement, calls) = ElementCanvas.Draw(Make(items, 10, 10), Space);

        Assert.Equal((Fit.Full, new Size(500, 20)), (measurement.Fit, measurement.Size));
        AssertPlaces([(0, 0)], calls);
    }

    [Fact]
    public void AWrapWithNoItemsIsFullAndFlat()
    {
        var bounded = Make([]).Measure(Space, Page());
        var unbounded = Make([]).Measure(new Size(double.PositiveInfinity, 120), Page());

        Assert.Equal((Fit.Full, new Size(500, 0)), (bounded.Fit, bounded.Size));
        Assert.Equal((Fit.Full, new Size(0, 0)), (unbounded.Fit, unbounded.Size));
    }

    [Fact]
    public void ALineThatDoesntFitEndsThePart()
    {
        var wrap = Make(Blocks(10, 150, 40), 10, 10);

        var (first, firstCalls) = ElementCanvas.Draw(wrap, Space);
        var (second, secondCalls) = ElementCanvas.Draw(wrap, Space);

        Assert.Equal((Fit.Partial, new Size(500, 90)), (first.Fit, first.Size));
        AssertPlaces([(0, 0), (160, 0), (320, 0), (0, 50), (160, 50), (320, 50)], firstCalls);
        Assert.Equal((Fit.Full, new Size(500, 90)), (second.Fit, second.Size));
        AssertPlaces([(0, 0), (160, 0), (320, 0), (0, 50)], secondCalls);
    }

    [Fact]
    public void AFirstLineThatDoesntFitIsNone()
    {
        var wrap = Make([Block("Tall", 150, 130)]);
        var unbounded = Make([Block("Tall", 150, 130), Block("A", 100, 10)], 10);

        var measurement = wrap.Measure(Space, Page());
        var atInfinity = unbounded.Measure(new Size(double.PositiveInfinity, 120), Page());

        Assert.Equal(Fit.None, measurement.Fit);
        Assert.Same(wrap, measurement.Source);
        Assert.Equal((Space, (Size?)new Size(500, 130)), (measurement.Space, measurement.Needed));
        Assert.Equal((Fit.None, (Size?)new Size(260, 130)), (atInfinity.Fit, atInfinity.Needed));
    }

    [Fact]
    public void ItDrawsInTheHeightItIsGiven()
    {
        var wrap = Make(Blocks(10, 150, 40), 10, 10);
        var page = Page();
        var canvas = new RecordingCanvas();
        canvas.BeginPage(595, 842);

        _ = wrap.Measure(Space, page);
        _ = wrap.Draw(new Size(500, 60), canvas, page);
        canvas.EndPage();
        var after = wrap.Measure(Space, page);

        AssertPlaces([(0, 0), (160, 0), (320, 0)], canvas.Pages[0].Calls);
        Assert.Equal((Fit.Partial, new Size(500, 90)), (after.Fit, after.Size));
    }

    [Fact]
    public void KeepsTheContract()
    {
        Size[] sizes = [new(500, 120), new(500, 45), new(500, 30), new(310, 120), new(160, 100)];

        ElementContract.Check(() => Make(Blocks(10, 150, 40), 10, 10), sizes);
        ElementContract.Check(() => Make(Blocks(10, 150, 40), 10, 10, TextAlignment.Justify, VerticalAlignment.Bottom), sizes);
        ElementContract.Check(() => Make([]), sizes);
    }

    [Fact]
    public void AFinishedWrapsDrawReturnsTrue()
    {
        var wrap = Make(Blocks(2, 150, 20));
        var page = Page();
        var canvas = new RecordingCanvas();
        canvas.BeginPage(595, 842);

        var first = wrap.Draw(Space, canvas, page);
        var again = wrap.Draw(Space, canvas, page);
        canvas.EndPage();

        Assert.Equal((true, true), (first, again));
    }

    [Fact]
    public void ShowsPageCountIfAnItemDoes()
    {
        Assert.True(Make([Block("A", 10, 10), new PageCountBlock("Count", _ => 10)]).ShowsPageCount);
        Assert.False(Make(Blocks(2, 10, 10)).ShowsPageCount);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void TheSpacingsAreChecked(double spacing)
    {
        var horizontal = Assert.Throws<ArgumentOutOfRangeException>(() => Make([], spacing, 0));
        var vertical = Assert.Throws<ArgumentOutOfRangeException>(() => Make([], 0, spacing));

        Assert.Equal(("horizontal", "vertical"), (horizontal.ParamName, vertical.ParamName));
    }

    private static Wrap Make(
        IEnumerable<Element> items,
        double horizontal = 0,
        double vertical = 0,
        TextAlignment alignment = TextAlignment.Left,
        VerticalAlignment itemAlignment = VerticalAlignment.Top) =>
        new(items, horizontal, vertical, alignment, itemAlignment);

    private static FixedBlock[] Blocks(int count, double width, double height) =>
        [.. Enumerable.Range(0, count).Select(_ => Block("Block", width, height))];

    private static FixedBlock Block(string name, double width, double height) => new(name, width, height, Blue);

    private static PageContext Page() => new(1, 1, isRenderPass: true);

    // The Blue rectangles' places, in the order drawn, within 1e-9.
    private static void AssertPlaces(IEnumerable<(double X, double Y)> expected, List<CanvasCall> calls)
    {
        var want = expected.ToList();
        var drawn = calls.Where(call => call.Kind == "Rectangle" && call.Color == Blue).Select(call => (call.X, call.Y)).ToList();
        Assert.Equal(want.Count, drawn.Count);
        for (var k = 0; k < want.Count; k++)
        {
            Assert.True(
                Math.Abs(want[k].X - drawn[k].X) < 1e-9 && Math.Abs(want[k].Y - drawn[k].Y) < 1e-9,
                $"Block {k + 1} stands at {drawn[k]}, not {want[k]}.");
        }
    }
}
