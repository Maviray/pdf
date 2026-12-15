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

    // Review Focus 2: the outermost box is 100 x 40, so a radius of 30 becomes 20 before the bands take their share. With
    // bands above and below, the box alone, 100 x 20, would make it 10.
    [Fact]
    public void RadiiAreMadeSmallerOnTheOutermostBoxFirst()
    {
        AssertRadii(new CornerRadii((0, 20), (20, 20), (20, 20), (0, 20)), new Rounding(30, 20, 0, 0, 0, false).RadiiOf(80, 40));
        AssertRadii(new CornerRadii((20, 10), (20, 10), (20, 10), (20, 10)), new Rounding(30, 0, 10, 0, 10, false).RadiiOf(100, 20));
    }

    private static void AssertRadii(CornerRadii expected, CornerRadii actual)
    {
        (double X, double Y)[] wanted = [expected.TopLeft, expected.TopRight, expected.BottomRight, expected.BottomLeft];
        (double X, double Y)[] found = [actual.TopLeft, actual.TopRight, actual.BottomRight, actual.BottomLeft];
        for (var i = 0; i < 4; i++)
        {
            Assert.Equal(wanted[i].X, found[i].X, 0.0001);
            Assert.Equal(wanted[i].Y, found[i].Y, 0.0001);
        }
    }
}
