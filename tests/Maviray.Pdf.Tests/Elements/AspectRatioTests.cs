using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Elements;

// AspectRatio (spec TR-06; P3.18 plan, rulings 7 and 9), at 2: a box twice as wide as it is tall, from the width, or in an
// unbounded width from the height, given to the child as Width and Height would give it.
public sealed class AspectRatioTests
{
    private const string NeedsABound = "an aspect ratio needs a bounded width or a bounded height.";

    private static readonly RgbColor Blue = new(0, 0, 1);

    [Fact]
    public void TheBoxTakesTheWidth()
    {
        var (measurement, calls) = ElementCanvas.Draw(new AspectRatio(2, new SpaceProbe("Probe", 10, 10, Blue)), new Size(100, 400));

        Assert.Equal((Fit.Full, new Size(100, 50), "AspectRatio"), (measurement.Fit, measurement.Size, measurement.Source.Path));
        Assert.Equal(new CanvasCall("Rectangle", 0, 0, 100, 50, Blue), Assert.Single(calls));
    }

    [Fact]
    public void AnUnboundedWidthTakesTheHeight()
    {
        var measurement = new AspectRatio(2, Block(10, 10)).Measure(new Size(double.PositiveInfinity, 40), Page());

        Assert.Equal((Fit.Full, new Size(80, 40)), (measurement.Fit, measurement.Size));
    }

    [Fact]
    public void BothUnboundedThrows()
    {
        var unbounded = new Size(double.PositiveInfinity, double.PositiveInfinity);

        var error = Assert.Throws<LayoutException>(() => new AspectRatio(2, Block(10, 10)).Measure(unbounded, Page()));

        Assert.Equal("Page 1 > AspectRatio: " + NeedsABound, error.Message);
    }

    [Fact]
    public void AHeightThatIsntThereDoesntFit()
    {
        var measurement = new AspectRatio(2, Block(10, 10)).Measure(new Size(100, 40), Page());

        Assert.Equal((Fit.None, "AspectRatio", (Size?)new Size(100, 50)), (measurement.Fit, measurement.Source.Path, measurement.Needed));
    }

    // The child's own size doesn't change the box, and a child too wide for it doesn't fit, as in Width(100).Height(50).
    [Fact]
    public void TheChildGetsTheBoxAsWidthAndHeightGiveIt()
    {
        var small = new AspectRatio(2, Block(30, 20)).Measure(new Size(100, 400), Page());
        var wide = new AspectRatio(2, Block(120, 10)).Measure(new Size(100, 400), Page());

        Assert.Equal((Fit.Full, new Size(100, 50)), (small.Fit, small.Size));
        Assert.Equal((Fit.None, "AspectRatio > Block", (Size?)new Size(120, 10)), (wide.Fit, wide.Source.Path, wide.Needed));
    }

    private static FixedBlock Block(double width, double height) => new("Block", width, height, Blue);

    private static PageContext Page() => new(1, 1, isRenderPass: true);
}
