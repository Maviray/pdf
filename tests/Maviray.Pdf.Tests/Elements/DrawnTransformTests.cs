using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Elements;

// Rotate, Translate and the flips (spec TR-01 to TR-03; P3.18 plan, ruling 7): the child's layout, drawn through one
// transform for the box it is drawn in.
public sealed class DrawnTransformTests
{
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly Size Box = new(100, 40);

    // About the box's centre (50, 20), a quarter turn maps (x, y) to (70 - y, x - 30).
    [Fact]
    public void ARotationTurnsAboutTheCentreOfItsBox()
    {
        var (measurement, calls) = ElementCanvas.Draw(DrawnTransform.Rotate(90, Block()), Box);

        Assert.Equal((Fit.Full, new Size(100, 40), "Rotate"), (measurement.Fit, measurement.Size, measurement.Source.Path));
        CanvasCall[] expected =
        [
            new("Transform", 0, 0, Transform: new Transform(0, 1, -1, 0, 70, -30)),
            new("Rectangle", 0, 0, 100, 40, Blue),
            new("EndTransform", 0, 0),
        ];
        Assert.Equal(expected, calls);
    }

    [Fact]
    public void AMoveAndTheFlipsHaveTheirMatrices()
    {
        Assert.Equal(("Translate", new Transform(1, 0, 0, 1, 5, -3)), Pushed(DrawnTransform.Translate(5, -3, Block())));
        Assert.Equal(("FlipHorizontal", new Transform(-1, 0, 0, 1, 100, 0)), Pushed(DrawnTransform.FlipHorizontal(Block())));
        Assert.Equal(("FlipVertical", new Transform(1, 0, 0, -1, 0, 40)), Pushed(DrawnTransform.FlipVertical(Block())));
    }

    [Fact]
    public void ItsLayoutIsItsChilds()
    {
        ElementContract.Check(
            () => DrawnTransform.Rotate(30, Lines()),
            new Size(500, 700), new Size(100, 250), new Size(50, 15), new Size(0, 0));

        var space = new Size(100, 250);
        var child = Lines().Measure(space, Page());
        var measurement = DrawnTransform.Rotate(30, Lines()).Measure(space, Page());

        Assert.Equal((Fit.Partial, child.Size), (measurement.Fit, measurement.Size));
    }

    // The element's name in paths, and the transform it pushes for the 100 x 40 box.
    private static (string Path, Transform? Transform) Pushed(Element element)
    {
        var (measurement, calls) = ElementCanvas.Draw(element, Box);
        return (measurement.Source.Path, calls[0].Transform);
    }

    private static FixedBlock Block() => new("Block", 100, 40, Blue);

    private static SplittingBlock Lines() => new("Lines", 40, 12, 30, Blue);

    private static PageContext Page() => new(1, 1, isRenderPass: true);
}
