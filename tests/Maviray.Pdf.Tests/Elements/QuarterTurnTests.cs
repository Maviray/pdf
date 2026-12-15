using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Layout;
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

    private static FixedBlock Block(double width, double height) => new("Block", width, height, Blue);

    private static PageContext Page() => new(1, 1, isRenderPass: true);
}
