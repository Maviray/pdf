using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Text;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Elements;

// TurnLeft and TurnRight (spec TR-03; P3.18 plan, ruling 7): the child laid out turned, in its space with the sides
// swapped, and kept on one page.
public sealed class QuarterTurnTests
{
    private const string KeptOnOnePage = "a turned element is kept on one page, and its content doesn't fit in the space.";

    private static readonly RgbColor Blue = new(0, 0, 1);

    [Fact]
    public void TheChildIsMeasuredWithTheSidesSwapped()
    {
        var probe = new MeasureProbe("Probe", 10, 10);

        _ = new QuarterTurn(left: true, probe).Measure(new Size(100, 40), Page());

        Assert.Equal([new Size(40, 100)], probe.Spaces);
    }

    // Turned left, the child's (x, y) lands at (y, 30 - x) in the 80 x 30 box; turned right, at (80 - y, x).
    [Fact]
    public void ItsSizeIsTheChildsTurned()
    {
        var (measurement, calls) = ElementCanvas.Draw(new QuarterTurn(left: true, Block(30, 80)), new Size(80, 30));
        var right = ElementCanvas.Draw(new QuarterTurn(left: false, Block(30, 80)), new Size(80, 30));

        Assert.Equal((Fit.Full, new Size(80, 30), "TurnLeft"), (measurement.Fit, measurement.Size, measurement.Source.Path));
        CanvasCall[] expected =
        [
            new("Transform", 0, 0, Transform: new Transform(0, -1, 1, 0, 0, 30)),
            new("Rectangle", 0, 0, 30, 80, Blue),
            new("EndTransform", 0, 0),
        ];
        Assert.Equal(expected, calls);
        Assert.Equal(("TurnRight", new Transform(0, 1, -1, 0, 80, 0)), (right.Measurement.Source.Path, right.Calls[0].Transform));
    }

    // As an inline element is measured first, in an unbounded space (IE-01).
    [Fact]
    public void AnUnboundedWidthGivesTheChildAnUnboundedHeight()
    {
        var probe = new MeasureProbe("Probe", 10, 10);

        _ = new QuarterTurn(left: true, probe).Measure(new Size(double.PositiveInfinity, 40), Page());

        Assert.Equal([new Size(40, double.PositiveInfinity)], probe.Spaces);
    }

    [Fact]
    public void AChildThatSplitsDoesntFit()
    {
        var measurement = new QuarterTurn(left: true, new SplittingBlock("Lines", 40, 12, 30, Blue)).Measure(new Size(100, 40), Page());

        Assert.Equal((Fit.None, "TurnLeft", KeptOnOnePage), (measurement.Fit, measurement.Source.Path, measurement.Reason));
    }

    // A turn passes on the reason its content knows, from the element that knows it (P3.18 review, minor 1).
    [Fact]
    public void AChildsReasonIsPassedOn()
    {
        var inner = new QuarterTurn(left: true, new SplittingBlock("Lines", 40, 12, 30, Blue));

        var measurement = new QuarterTurn(left: true, inner).Measure(new Size(100, 40), Page());

        Assert.Equal((Fit.None, "TurnLeft > TurnLeft", KeptOnOnePage), (measurement.Fit, measurement.Source.Path, measurement.Reason));
    }

    [Fact]
    public void AChildThatNeverFitsNeedsItsTurnedSize()
    {
        var measurement = new QuarterTurn(left: true, Block(30, 200)).Measure(new Size(100, 40), Page());

        Assert.Equal((Fit.None, "TurnLeft", (Size?)new Size(200, 30)), (measurement.Fit, measurement.Source.Path, measurement.Needed));
    }

    // The row needs 60 of the 40. A page with more height left has them, so this isn't an error yet (#288).
    [Fact]
    public void AChildThatNeedsMoreWidthThanTheHeightDoesntFit()
    {
        var row = new Row([new RowItem(RowItemKind.Fixed, 60, Block(60, 10))], 0);

        var measurement = new QuarterTurn(left: true, row).Measure(new Size(100, 40), Page());

        Assert.Equal((Fit.None, "TurnLeft > Row", new Size(40, 100)), (measurement.Fit, measurement.Source.Path, measurement.Space));
        Assert.Equal("its fixed and auto items and spacing need 60 pt, and the space is 40 pt.", measurement.Reason);
    }

    // 200 high, the box would be 100 wide, and the width is 40. In its own height of 80 it fits (#285).
    [Fact]
    public void WhereContentKeepsItsHeightsAChildThatDoesntFitGetsItsOwn()
    {
        var turn = new QuarterTurn(left: true, new AspectRatio(2, new FillingBlock("Box", 10, Blue)));
        var space = new Size(40, 200);
        var canvas = new RecordingCanvas();
        canvas.BeginPage(595, 842);

        var ordinary = turn.Measure(space, Page());
        var own = turn.Measure(space, Page().KeepingOwnHeights());
        _ = turn.Draw(space, canvas, Page().KeepingOwnHeights());
        canvas.EndPage();

        Assert.Equal(Fit.None, ordinary.Fit);
        Assert.Equal((Fit.Full, new Size(40, 80)), (own.Fit, own.Size));
        CanvasCall[] expected =
        [
            new("Transform", 0, 0, Transform: new Transform(0, -1, 1, 0, 0, 80)),
            new("Rectangle", 0, 0, 80, 40, Blue),
            new("EndTransform", 0, 0),
        ];
        Assert.Equal(expected, canvas.Pages[0].Calls);
    }

    [Fact]
    public void WhereContentKeepsItsHeightsAChildThatFitsStillFillsTheHeight()
    {
        var probe = new SpaceProbe("Probe", 30, 10, Blue);
        var wrap = new Wrap([probe], 0, 0, TextAlignment.Left, VerticalAlignment.Top);

        var measurement = new QuarterTurn(left: true, wrap).Measure(new Size(40, 200), Page().KeepingOwnHeights());

        Assert.Equal((Fit.Full, new Size(10, 200)), (measurement.Fit, measurement.Size));
    }

    // In an unbounded height it answers for the height that it is then drawn in, and not for more than the space.
    [Fact]
    public void WhereContentKeepsItsHeightsAChildMustFitInItsOwn()
    {
        var turn = new QuarterTurn(left: true, new Column([SizeLimit.Height(40, new AspectRatio(2, Block(10, 10))), Block(200, 10)], 0));
        var unbounded = new Size(50, double.PositiveInfinity);

        Assert.Equal((Fit.Full, new Size(50, 200)), (turn.Measure(unbounded, Page()).Fit, turn.Measure(unbounded, Page()).Size));
        Assert.Equal(Fit.None, turn.Measure(unbounded, Page().KeepingOwnHeights()).Fit);
        Assert.Equal(Fit.None, turn.Measure(new Size(50, 150), Page().KeepingOwnHeights()).Fit);
    }

    // A picture or a box of a ratio takes no space in a width of 0, and would be lost without an error (#285).
    [Fact]
    public void WithNoHeightLeftAChildThatTakesOneDoesntFit()
    {
        var turn = new QuarterTurn(left: true, new AspectRatio(2, Block(0, 0)));

        var ordinary = turn.Measure(new Size(40, 0), Page());
        var own = turn.Measure(new Size(40, 0), Page().KeepingOwnHeights());

        Assert.Equal((Fit.None, "TurnLeft", (Size?)new Size(40, 80)), (ordinary.Fit, ordinary.Source.Path, ordinary.Needed));
        Assert.Equal((Fit.None, (Size?)new Size(40, 80)), (own.Fit, own.Needed));
        Assert.Equal((Fit.Full, new Size(2, 4)), (turn.Measure(new Size(40, 4), Page()).Fit, turn.Measure(new Size(40, 4), Page()).Size));
    }

    // In its own width the first box takes the whole height, and the block below it doesn't fit.
    [Fact]
    public void WithNoHeightLeftAChildThatDoesntFitAtItsOwnWidthDoesntFit()
    {
        var turn = new QuarterTurn(left: true, new Column([new AspectRatio(2, Block(0, 0)), Block(0, 10)], 0));

        Assert.Equal((Fit.None, "TurnLeft"), (turn.Measure(new Size(40, 0), Page()).Fit, turn.Measure(new Size(40, 0), Page()).Source.Path));
    }

    [Fact]
    public void WithNoHeightLeftAChildThatTakesNoneFits()
    {
        var measurement = new QuarterTurn(left: true, Block(0, 10)).Measure(new Size(40, 0), Page());

        Assert.Equal((Fit.Full, new Size(10, 0)), (measurement.Fit, measurement.Size));
    }

    // The block is 100 wide, so turned it is 100 high.
    [Fact]
    public void WhereContentKeepsItsHeightsAChildWiderThanTheHeightDoesntFit()
    {
        var turn = new QuarterTurn(left: true, Block(100, 10));

        var tooLow = turn.Measure(new Size(50, 60), Page().KeepingOwnHeights());
        var highEnough = turn.Measure(new Size(50, 100), Page().KeepingOwnHeights());

        Assert.Equal((Fit.None, (Size?)new Size(10, 100)), (tooLow.Fit, tooLow.Needed));
        Assert.Equal((Fit.Full, new Size(10, 100)), (highEnough.Fit, highEnough.Size));
    }

    private static FixedBlock Block(double width, double height) => new("Block", width, height, Blue);

    private static PageContext Page() => new(1, 1, isRenderPass: true);
}
