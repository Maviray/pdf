using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Elements;

// Rounded backgrounds and borders, and the CornerRadius element (spec DC-01; P3.19 plan, rulings 5 to 7), drawn in a
// box of 100 x 40. The child is a blue block the size of the space it gets.
public sealed class CornerRadiusTests
{
    private static readonly RgbColor Red = new(1, 0, 0);
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly Size Box = new(100, 40);
    private static readonly Rounding Outermost = new(8, 0, 0, 0, 0, false);

    [Fact]
    public void ARoundedBackgroundFillsItsRoundedBox()
    {
        var (_, calls) = ElementCanvas.Draw(new Background(Red, Block(100, 40), rounding: Outermost), Box);

        Assert.Equal(["Path", "Rectangle"], calls.Select(call => call.Kind));
        Assert.Equal((0.0, 0.0, Red), (calls[0].X, calls[0].Y, calls[0].Color));
        AssertPath(RoundedBox.Path(0, 0, 100, 40, CornerRadii.Uniform(8)), calls[0]);
    }

    [Fact]
    public void TheChainsLastElementClipsItsChild()
    {
        var (_, calls) = ElementCanvas.Draw(new Background(Red, Block(100, 40), rounding: Outermost with { Clips = true }), Box);

        Assert.Equal(["Path", "Clip", "Rectangle", "EndClip"], calls.Select(call => call.Kind));
        var box = RoundedBox.Path(0, 0, 100, 40, CornerRadii.Uniform(8));
        AssertPath(box, calls[0]);
        AssertPath(box, calls[1]);
    }

    [Fact]
    public void ARoundedBorderFillsTheRingBetweenItsOutlineAndItsChilds()
    {
        var (_, calls) = ElementCanvas.Draw(new Border(2, 2, 2, 2, Red, Block(96, 36), rounding: Outermost), Box);

        Assert.Equal(["Rectangle", "Path"], calls.Select(call => call.Kind));
        Assert.Equal((2.0, 2.0, 96.0, 36.0), (calls[0].X, calls[0].Y, calls[0].Width, calls[0].Height));
        Assert.Equal((0.0, 0.0, Red), (calls[1].X, calls[1].Y, calls[1].Color));
        AssertPath(RoundedBox.Ring(0, 0, 100, 40, CornerRadii.Uniform(8), 2, 2, 96, 36, CornerRadii.Uniform(6)), calls[1]);
    }

    // The chain's last border clips its child to its inner box, with the inner radii.
    [Fact]
    public void ABorderThatEndsTheChainClipsItsChildToItsInnerBox()
    {
        var (_, calls) = ElementCanvas.Draw(new Border(2, 2, 2, 2, Red, Block(96, 36), rounding: Outermost with { Clips = true }), Box);

        Assert.Equal(["Clip", "Rectangle", "EndClip", "Path"], calls.Select(call => call.Kind));
        Assert.Equal((0.0, 0.0), (calls[0].X, calls[0].Y));
        AssertPath(RoundedBox.Path(2, 2, 96, 36, CornerRadii.Uniform(6)), calls[0]);
    }

    [Fact]
    public void ABandOfNoWidthTapers()
    {
        var (_, calls) = ElementCanvas.Draw(new Border(4, 0, 0, 0, Red, Block(96, 40), rounding: Outermost), Box);

        Assert.Equal(["Rectangle", "Path"], calls.Select(call => call.Kind));
        var inner = new CornerRadii((4, 8), (8, 8), (8, 8), (4, 8));
        AssertPath(RoundedBox.Ring(0, 0, 100, 40, CornerRadii.Uniform(8), 4, 0, 96, 40, inner), calls[1]);
    }

    // The bands outside take the whole radius, so nothing is rounded.
    [Fact]
    public void ZeroRadiiDrawAsToday()
    {
        var space = new Size(80, 20);
        var rounding = new Rounding(8, 10, 10, 10, 10, false);

        var (_, filled) = ElementCanvas.Draw(new Background(Red, Block(80, 20), rounding: rounding), space);
        var (_, framed) = ElementCanvas.Draw(new Border(10, 10, 10, 10, Red, Block(60, 0), rounding: rounding), space);

        Assert.Equal(["Rectangle", "Rectangle"], filled.Select(call => call.Kind));
        Assert.Equal((0.0, 0.0, 80.0, 20.0, (RgbColor?)Red), (filled[0].X, filled[0].Y, filled[0].Width, filled[0].Height, filled[0].Color));
        Assert.DoesNotContain(framed, call => call.Kind != "Rectangle");
        (double X, double Y, double Width, double Height)[] bands = [(0, 0, 80, 10), (0, 10, 80, 10), (0, 0, 10, 20), (70, 0, 10, 20)];
        Assert.Equal(bands, framed.Skip(1).Select(call => (call.X, call.Y, call.Width, call.Height)));
    }

    [Fact]
    public void WithNoChainItClipsItsChildToItsRoundedBox()
    {
        var (measurement, calls) = ElementCanvas.Draw(new CornerRadius(8, clips: true, Block(100, 40)), Box);
        var (_, unclipped) = ElementCanvas.Draw(new CornerRadius(8, clips: false, Block(100, 40)), Box);

        Assert.Equal((Fit.Full, new Size(100, 40), "CornerRadius"), (measurement.Fit, measurement.Size, measurement.Source.Path));
        Assert.Equal(["Clip", "Rectangle", "EndClip"], calls.Select(call => call.Kind));
        AssertPath(RoundedBox.Path(0, 0, 100, 40, CornerRadii.Uniform(8)), calls[0]);
        Assert.Equal(["Rectangle"], unclipped.Select(call => call.Kind));
    }

    // Review minor 2: with no chain, a radius larger than the box is made smaller for it, so a square photo becomes a
    // circle, and this box a pill.
    [Fact]
    public void WithNoChainALargeRadiusIsMadeSmallerForItsBox()
    {
        var (_, calls) = ElementCanvas.Draw(new CornerRadius(1000, clips: true, Block(100, 40)), Box);

        AssertPath(RoundedBox.Path(0, 0, 100, 40, CornerRadii.Uniform(20)), calls[0]);
    }

    [Fact]
    public void ItsLayoutIsItsChilds()
    {
        ElementContract.Check(
            () => new CornerRadius(8, true, Lines()),
            new Size(500, 700), new Size(100, 250), new Size(50, 15), new Size(0, 0));

        var space = new Size(100, 250);
        var child = Lines().Measure(space, Page());
        var measurement = new CornerRadius(8, true, Lines()).Measure(space, Page());

        Assert.Equal((Fit.Partial, child.Size), (measurement.Fit, measurement.Size));
    }

    private static void AssertPath(VectorPath expected, CanvasCall call) => Assert.Equal(expected.Commands, call.Path!.Commands);

    private static FixedBlock Block(double width, double height) => new("Block", width, height, Blue);

    private static SplittingBlock Lines() => new("Lines", 40, 12, 30, Blue);

    private static PageContext Page() => new(1, 1, isRenderPass: true);
}
