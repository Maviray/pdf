using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Elements;

// ShrinkToFit (spec TR-05; P3.18 plan, rulings 8 and 12): the child drawn at the largest scale, 1 or a multiple of 1/1024,
// at which it fits in full in the space over the scale.
public sealed class ShrinkToFitTests
{
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly Size Space = new(100, 40);

    [Fact]
    public void AChildThatFitsIsDrawnAtFullSize()
    {
        var (measurement, calls) = ElementCanvas.Draw(new ShrinkToFit(Block(50, 20)), Space);

        Assert.Equal((Fit.Full, new Size(50, 20), "ShrinkToFit"), (measurement.Fit, measurement.Size, measurement.Source.Path));
        Assert.Equal(Transform.Identity, calls[0].Transform);
    }

    [Fact]
    public void AChildTooLargeIsDrawnAtTheLargestScaleThatFits()
    {
        var (measurement, calls) = ElementCanvas.Draw(new ShrinkToFit(Block(200, 50)), Space);

        Assert.Equal((Fit.Full, new Size(100, 25)), (measurement.Fit, measurement.Size));
        Assert.Equal(new Transform(0.5, 0, 0, 0.5, 0, 0), calls[0].Transform);
    }

    // 300 s must be at most 100, so s is at most 1/3: 341/1024, as 342/1024 leaves 299.4 pt for 300.
    [Fact]
    public void TheScaleIsAMultipleOfA1024th()
    {
        var measurement = new ShrinkToFit(Block(300, 10)).Measure(Space, Page());

        Assert.Equal((Fit.Full, new Size(99.90234375, 3.330078125)), (measurement.Fit, measurement.Size));
    }

    // At 1/1024 the child gets 102,400 pt of width, half of what it needs.
    [Fact]
    public void NoScaleThatFitsIsNone()
    {
        var measurement = new ShrinkToFit(Block(200_000, 10)).Measure(Space, Page());

        Assert.Equal(
            (Fit.None, "ShrinkToFit", "it doesn't fit in full even at the smallest scale, 1/1024."),
            (measurement.Fit, measurement.Source.Path, measurement.Reason));
    }

    private static FixedBlock Block(double width, double height) => new("Block", width, height, Blue);

    private static PageContext Page() => new(1, 1, isRenderPass: true);
}
