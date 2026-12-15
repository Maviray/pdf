using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Elements;

// The Shadow element (spec DC-02; P3.19 plan, ruling 8), drawn in a box of 100 x 40 under a blue block. The arguments
// are in the element's order: colour, blur, offsets, spread, opacity, radius.
public sealed class ShadowTests
{
    private static readonly RgbColor Black = new(0, 0, 0);
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly Size Box = new(100, 40);

    [Fact]
    public void AShadowIsDrawnUnderItsChild()
    {
        var (measurement, calls) = ElementCanvas.Draw(new Shadow(Black, 6, 2, 3, 0, 0.5, 0, Block()), Box);

        Assert.Equal((Fit.Full, new Size(100, 40), "Shadow"), (measurement.Fit, measurement.Size, measurement.Source.Path));
        Assert.Equal(["Shadow", "Rectangle"], calls.Select(call => call.Kind));
        Assert.Equal((0.0, 0.0, (RgbColor?)Black, 0.5), (calls[0].X, calls[0].Y, calls[0].Color, calls[0].Opacity));
        Assert.Equal(new ShadowShape(2, 3, 100, 40, 0, 6), calls[0].Shadow);
    }

    // The box makes a radius of 30 into 20 before the spread grows it.
    [Fact]
    public void SpreadGrowsTheShapeAndItsRadius()
    {
        Assert.Equal(new ShadowShape(-4, -4, 108, 48, 12, 6), Shape(spread: 4, radius: 8));
        Assert.Equal(new ShadowShape(-2, -2, 104, 44, 22, 6), Shape(spread: 2, radius: 30));
    }

    [Fact]
    public void ASharpShapeStaysSharpWhenSpread() => Assert.Equal(0, Shape(spread: 5, radius: 0)!.Value.Radius);

    // Review: under a card that doesn't stretch, the shape is the child's height in a taller box, and its radius of 30
    // is fitted to it.
    [Fact]
    public void AShadowThatDoesntStretchIsItsChildsHeight()
    {
        var (_, calls) = ElementCanvas.Draw(new Shadow(Black, 6, 0, 0, 0, 1, 30, Block(), stretch: false), new Size(100, 80));

        Assert.Equal(new ShadowShape(0, 0, 100, 40, 20, 6), calls[0].Shadow);
    }

    [Fact]
    public void AShapeShrunkToNothingIsntDrawn()
    {
        Assert.Null(Shape(spread: -20, radius: 0));
        Assert.Equal(0, Shape(spread: -2, radius: 1)!.Value.Radius);
    }

    [Fact]
    public void NoOpacityDrawsNothing()
    {
        var (_, calls) = ElementCanvas.Draw(new Shadow(Black, 6, 2, 3, 0, 0, 0, Block()), Box);

        Assert.Equal(["Rectangle"], calls.Select(call => call.Kind));
    }

    [Fact]
    public void ItsLayoutIsItsChilds()
    {
        ElementContract.Check(
            () => new Shadow(Black, 6, 2, 3, 1, 0.5, 8, Lines()),
            new Size(500, 700), new Size(100, 250), new Size(50, 15), new Size(0, 0));

        var space = new Size(100, 250);
        var child = Lines().Measure(space, Page());
        var measurement = new Shadow(Black, 6, 2, 3, 1, 0.5, 8, Lines()).Measure(space, Page());

        Assert.Equal((Fit.Partial, child.Size), (measurement.Fit, measurement.Size));
    }

    // The shape a shadow of blur 6, no offsets and full opacity draws in the box, or null when it draws none.
    private static ShadowShape? Shape(double spread, double radius)
    {
        var (_, calls) = ElementCanvas.Draw(new Shadow(Black, 6, 0, 0, spread, 1, radius, Block()), Box);
        return calls.SingleOrDefault(call => call.Kind == "Shadow")?.Shadow;
    }

    private static FixedBlock Block() => new("Block", 100, 40, Blue);

    private static SplittingBlock Lines() => new("Lines", 40, 12, 30, Blue);

    private static PageContext Page() => new(1, 1, isRenderPass: true);
}
