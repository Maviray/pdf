using Maviray.Pdf.Drawing;

namespace Maviray.Pdf.Tests.Drawing;

// The canvas's affine map (P3.18 plan, ruling 1): x' = A x + C y + E and y' = B x + D y + F, with y growing downward.
public sealed class TransformTests
{
    [Fact]
    public void ARotationByQuarterTurnsIsExact()
    {
        Assert.Equal(new Transform(0, 1, -1, 0, 0, 0), Transform.Rotation(90));
        Assert.Equal(new Transform(0, -1, 1, 0, 0, 0), Transform.Rotation(-90));
        Assert.Equal(new Transform(-1, 0, 0, -1, 0, 0), Transform.Rotation(180));
        Assert.Equal(Transform.Rotation(90), Transform.Rotation(450));
        Assert.True(Transform.Rotation(360).IsIdentity);
    }

    // y grows downward, so (1, 0) turning toward (0, 1) turns clockwise as the page is seen.
    [Fact]
    public void ARotationTurnsClockwiseOnThePage()
    {
        var (x, y) = Transform.Rotation(30).Apply(1, 0);

        Assert.Equal(0.8660254037844386, x, 1e-12);
        Assert.Equal(0.5, y, 1e-12);
    }

    // Moved first, (1, 1) is at (11, 1), and scaled then, it is at (22, 3). The other order would give (12, 3).
    [Fact]
    public void ThenAppliesTheFirstTransformFirst()
    {
        var (x, y) = Transform.Translation(10, 0).Then(Transform.Scaling(2, 3)).Apply(1, 1);

        Assert.Equal(22, x);
        Assert.Equal(3, y);
    }

    [Fact]
    public void UprightTransformsKeepRectanglesUpright()
    {
        Assert.True(Transform.Scaling(-1, 1).IsUpright);
        Assert.True(Transform.Rotation(90).IsUpright);
        Assert.True(Transform.Translation(5, 5).IsUpright);
        Assert.False(Transform.Rotation(30).IsUpright);
    }
}
