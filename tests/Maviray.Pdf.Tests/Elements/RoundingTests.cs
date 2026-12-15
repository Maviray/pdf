using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;

namespace Maviray.Pdf.Tests.Elements;

// A box's corners in a rounded chain (spec DC-01; P3.19 plan, ruling 5): the outermost box takes the radius, made
// smaller for its own size, and each box inside takes that less the bands outside it.
public sealed class RoundingTests
{
    [Fact]
    public void TheOutermostBoxTakesTheRadius() =>
        Assert.Equal(CornerRadii.Uniform(8), new Rounding(8, 0, 0, 0, 0, false).RadiiOf(100, 40));

    [Fact]
    public void AnInnerBoxTakesTheRadiusLessTheBandsOutsideIt()
    {
        Assert.Equal(CornerRadii.Uniform(5), new Rounding(8, 3, 3, 3, 3, true).RadiiOf(94, 34));
        Assert.True(new Rounding(8, 10, 10, 10, 10, true).RadiiOf(80, 20).IsZero);
    }

    // Review Focus 2: the outermost box is 100 x 40, so a radius of 30 becomes 20 before the left band takes its share.
    [Fact]
    public void RadiiAreMadeSmallerOnTheOutermostBoxFirst()
    {
        var radii = new Rounding(30, 20, 0, 0, 0, false).RadiiOf(80, 40);

        (double X, double Y)[] expected = [(0, 20), (20, 20), (20, 20), (0, 20)];
        (double X, double Y)[] found = [radii.TopLeft, radii.TopRight, radii.BottomRight, radii.BottomLeft];
        for (var i = 0; i < 4; i++)
        {
            Assert.Equal(expected[i].X, found[i].X, 0.0001);
            Assert.Equal(expected[i].Y, found[i].Y, 0.0001);
        }
    }
}
