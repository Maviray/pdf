using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Writer;

/// <summary>The pixels a draw needs of its image (P4 image downsampling spec, DS-01; P4.8 plan, ruling 2).</summary>
public sealed class ImageDownsamplingTests
{
    // An inch and three quarters of one, at 150 pixels each: 150, and 112.5.
    [Fact]
    public void TheNeedIsRoundedUp() => Assert.Equal((150, 113), Pixels(1_200, 900, 72, 54));

    // The last needs 150.21, and has 1.505 times as many, though not one and a half times the 151 it is scaled to.
    [Theory]
    [InlineData(225, 72, 225)]
    [InlineData(226, 72, 150)]
    [InlineData(100, 72, 100)]
    [InlineData(226, 72.1, 151)]
    public void OnlyMoreThanOneAndAHalfTimesIsScaled(int pixels, double points, int expected) =>
        Assert.Equal((expected, expected), Pixels(pixels, pixels, points, points));

    // Images drawn at their own size, their resolution one and a half times the setting's. Neither the inches nor the ratio
    // are exact in binary.
    [Theory]
    [InlineData(300, 200)]
    [InlineData(225, 150)]
    [InlineData(144, 96)]
    public void ExactlyOneAndAHalfTimesIsKept(double imageResolution, double resolution)
    {
        for (var pixels = 1; pixels <= 6_000; pixels++)
        {
            var points = pixels * 72 / imageResolution;

            Assert.Equal((pixels, 5), Pixels(pixels, 5, points, 5 * 72 / imageResolution, resolution));
        }
    }

    // Of the second, only the height is over one and a half times. Of the third, only the width, and the two together aren't.
    [Theory]
    [InlineData(1_000, 100, 150, 100)]
    [InlineData(225, 400, 150, 150)]
    [InlineData(240, 150, 150, 150)]
    public void EachAxisIsOnItsOwn(int width, int height, int neededWidth, int neededHeight) =>
        Assert.Equal((neededWidth, neededHeight), Pixels(width, height, 72, 72));

    [Theory]
    [InlineData(0.01, 150, 1)]
    [InlineData(0, 150, 1)]
    [InlineData(0.01, double.Epsilon, 1)]
    [InlineData(0.01, double.MaxValue, 1_000)]
    [InlineData(1e300, double.MaxValue, 1_000)]
    public void AnAxisNeedsAtLeastOnePixel(double points, double resolution, int expected) =>
        Assert.Equal((expected, expected), Pixels(1_000, 1_000, points, points, resolution));

    private static (int Width, int Height) Pixels(int width, int height, double across, double down, double resolution = 150)
    {
        var image = JpegImage.Read(new TestJpegBuilder().Tables().Frame(width, height, 1).Scan(1).End().Build());
        return new ImageDownsampling(resolution, 85, (_, reason) => Assert.Fail(reason)).PixelsFor(image, (across, down));
    }
}
