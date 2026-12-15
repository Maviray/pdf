using Maviray.Pdf.Drawing;

namespace Maviray.Pdf.Tests.Drawing;

// A shadow's mask (spec DC-02; P3.19 plan, ruling 9): the shape at four pixels a point, with three standard deviations
// around it, its coverage from 4 x 4 samples a pixel, and three box blurs each way, in integers.
public sealed class ShadowMaskTests
{
    [Fact]
    public void TheMaskCoversThreeStandardDeviationsAroundTheShape()
    {
        var mask = new ShadowMask(100, 40, 0, 6);

        Assert.Equal((4.0, 9.0, 472, 232), (mask.Density, mask.Margin, mask.PixelWidth, mask.PixelHeight));
    }

    [Fact]
    public void TheBoxesFollowTheW3CRule() =>
        Assert.Equal((23, 4, 0), (ShadowMask.BoxSize(12), ShadowMask.BoxSize(2), ShadowMask.BoxSize(0.2)));

    // The blur reaches 33 pixels each way, and the shape starts 36 pixels in.
    [Fact]
    public void ItsMiddleIsFullAndItsRimEmpty()
    {
        var pixels = new ShadowMask(100, 40, 0, 6).Pixels();

        Assert.Equal(472 * 232, pixels.Length);
        Assert.Equal(255, pixels[(116 * 472) + 236]);
        Assert.All(pixels.Take(472), value => Assert.Equal(0, value));
        Assert.All(Enumerable.Range(0, 232).Select(row => pixels[row * 472]), value => Assert.Equal(0, value));
    }

    // The edge is at pixel 36, and the standard deviation is 12 pixels.
    [Fact]
    public void AStraightEdgeFallsAsAGaussian()
    {
        var mask = new ShadowMask(200, 200, 0, 6);
        var pixels = mask.Pixels();
        var row = mask.PixelHeight / 2;

        for (var i = 0; i <= 80; i++)
        {
            var expected = Phi((i + 0.5 - 36) / 12);
            var found = pixels[(row * mask.PixelWidth) + i] / 255.0;
            Assert.True(Math.Abs(found - expected) <= 0.03, $"Pixel {i} is {found}, not {expected} within 0.03.");
        }
    }

    // The margin is 3 pixels, and the corner's radius 80.
    [Fact]
    public void ARoundedShapeIsRoundedBeforeItIsBlurred()
    {
        var rounded = new ShadowMask(100, 60, 20, 0.5);
        var sharp = new ShadowMask(100, 60, 0, 0.5);

        Assert.Equal(3, rounded.Margin * rounded.Density);
        Assert.Equal(0, rounded.Pixels()[(3 * rounded.PixelWidth) + 3]);
        Assert.True(sharp.Pixels()[(3 * sharp.PixelWidth) + 3] > 50);
    }

    // Ruling 9's coverage, sample by sample. A blur this small blurs nothing, so each byte is its pixel's count of samples
    // in the rounded shape, times 4,096, as a byte. The corners' radius is 12 pixels.
    [Fact]
    public void EachPixelCountsItsSamplesInTheShape()
    {
        var mask = new ShadowMask(10, 6, 3, 0.1);
        var pixels = mask.Pixels();
        var left = mask.Margin * mask.Density;
        var top = left;
        var right = left + (10 * mask.Density);
        var bottom = top + (6 * mask.Density);
        var radius = 3 * mask.Density;

        for (var j = 0; j < mask.PixelHeight; j++)
        {
            for (var i = 0; i < mask.PixelWidth; i++)
            {
                var count = 0;
                for (var s = 0; s < 16; s++)
                {
                    var x = i + (((2 * (s % 4)) + 1) / 8.0);
                    var y = j + (((2 * (s / 4)) + 1) / 8.0);
                    var dx = x - Math.Clamp(x, left + radius, right - radius);
                    var dy = y - Math.Clamp(y, top + radius, bottom - radius);
                    count += x >= left && x <= right && y >= top && y <= bottom && (dx * dx) + (dy * dy) <= radius * radius ? 1 : 0;
                }

                Assert.Equal(((count * 4096 * 255) + 32_768) / 65_536, pixels[(j * mask.PixelWidth) + i]);
            }
        }
    }

    // The shape's edge is 0.6 pixels in, so half the samples of the first column count, and nothing blurs them.
    [Fact]
    public void ATinyBlurKeepsTheEdgesCoverage()
    {
        var mask = new ShadowMask(10, 10, 0, 0.1);

        Assert.Equal(42, mask.PixelWidth);
        Assert.Equal(128, mask.Pixels()[20 * mask.PixelWidth]);
    }

    // Review Focus 4: fewer pixels a point keep the mask within 2048 x 2048 pixels, rather than failing.
    [Fact]
    public void ALargeMaskHasFewerPixelsPerPoint()
    {
        var large = new ShadowMask(2000, 2000, 0, 10);
        var blurred = new ShadowMask(100, 40, 0, 1E+06);

        Assert.Equal((1.0, 2030, 2030), (large.Density, large.PixelWidth, large.PixelHeight));
        Assert.Equal((0.00048828125, 1465, 1465), (blurred.Density, blurred.PixelWidth, blurred.PixelHeight));
        Assert.Equal(1465 * 1465, blurred.Pixels().Length);
    }

    // The standard normal distribution, through Abramowitz and Stegun's 7.1.26 approximation of erf.
    private static double Phi(double x) => 0.5 * (1 + Erf(x / Math.Sqrt(2)));

    private static double Erf(double x)
    {
        var t = 1 / (1 + (0.3275911 * Math.Abs(x)));
        var polynomial = ((((((((1.061405429 * t) - 1.453152027) * t) + 1.421413741) * t) - 0.284496736) * t) + 0.254829592) * t;
        var y = 1 - (polynomial * Math.Exp(-x * x));
        return x < 0 ? -y : y;
    }
}
