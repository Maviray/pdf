using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Elements;

// Scale (spec TR-04; P3.18 plan, rulings 7 and 12): the child laid out in the space over the factors, drawn scaled, with
// its fit and splitting.
public sealed class ScaleElementTests
{
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly Size Space = new(100, 40);

    [Fact]
    public void TheChildIsMeasuredInTheSpaceOverTheFactors()
    {
        var probe = new MeasureProbe("Probe", 10, 10);

        _ = new ScaleElement(2, 0.5, probe).Measure(Space, Page());

        Assert.Equal([new Size(50, 80)], probe.Spaces);
    }

    [Fact]
    public void ItsSizeIsTheChildsTimesTheFactors()
    {
        var (measurement, calls) = ElementCanvas.Draw(new ScaleElement(2, 0.5, Block(30, 20)), Space);

        Assert.Equal((Fit.Full, new Size(60, 10), "Scale"), (measurement.Fit, measurement.Size, measurement.Source.Path));
        CanvasCall[] expected =
        [
            new("Transform", 0, 0, Transform: new Transform(2, 0, 0, 0.5, 0, 0)),
            new("Rectangle", 0, 0, 30, 20, Blue),
            new("EndTransform", 0, 0),
        ];
        Assert.Equal(expected, calls);
    }

    // (100 / 3) * 3 is a rounding past 100, which would not fit the space it was measured in.
    [Fact]
    public void ASizeNeverPassesTheSpace()
    {
        var measurement = new ScaleElement(3, 3, Block(100 / 3.0, 40 / 3.0)).Measure(Space, Page());

        Assert.Equal((Fit.Full, new Size(100, 40)), (measurement.Fit, measurement.Size));
    }

    // In 100 x 100, the child gets 200 x 200: 16 of its 30 lines, 40 x 192, drawn at half size.
    [Fact]
    public void ASplittingChildSplitsScaled()
    {
        ElementContract.Check(
            () => new ScaleElement(0.5, 0.5, Lines()),
            new Size(500, 700), new Size(100, 100), new Size(50, 15), new Size(0, 0));

        var measurement = new ScaleElement(0.5, 0.5, Lines()).Measure(new Size(100, 100), Page());

        Assert.Equal((Fit.Partial, new Size(20, 96)), (measurement.Fit, measurement.Size));
    }

    private static FixedBlock Block(double width, double height) => new("Block", width, height, Blue);

    private static SplittingBlock Lines() => new("Lines", 40, 12, 30, Blue);

    private static PageContext Page() => new(1, 1, isRenderPass: true);
}
