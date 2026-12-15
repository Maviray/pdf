using Maviray.Pdf.Drawing;

namespace Maviray.Pdf.Tests.Drawing;

// A box's four corners, each with its horizontal and vertical radius (P3.19 plan, ruling 1; spec DC-01).
public sealed class CornerRadiiTests
{
    [Fact]
    public void UniformRadiiAreEqualAtEveryCorner()
    {
        var radii = CornerRadii.Uniform(8);

        Assert.Equal(new CornerRadii((8, 8), (8, 8), (8, 8), (8, 8)), radii);
        Assert.False(radii.IsZero);
        Assert.True(CornerRadii.Uniform(0).IsZero);
    }

    // CSS's reduction: every radius times the smallest of 1 and each side over the radii along it.
    [Fact]
    public void RadiiThatAddUpToMoreThanASideAreMadeSmallerInProportion()
    {
        AssertRadii(CornerRadii.Uniform(20), CornerRadii.Uniform(30).FitTo(100, 40));
        Assert.Equal(CornerRadii.Uniform(10), CornerRadii.Uniform(10).FitTo(100, 40));

        var top = new CornerRadii((60, 20), (60, 20), (0, 0), (0, 0)).FitTo(100, 40);

        AssertRadii(new CornerRadii((50, 50 / 3.0), (50, 50 / 3.0), (0, 0), (0, 0)), top);
    }

    [Fact]
    public void InnerRadiiAreTheOuterLessTheBandsOutsideThem() =>
        Assert.Equal(new CornerRadii((6, 5), (0, 5), (0, 8), (6, 8)), CornerRadii.Uniform(8).Inset(2, 3, 10, 0));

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
