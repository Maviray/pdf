using System.Runtime.CompilerServices;
using Maviray.Pdf.Tests.Imaging;

namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// <see cref="Pillow.AreaAverage"/> (P4 image downsampling spec, RG-02; P4.9 plan, ruling 5), which the downsampling
/// sampler's images are compared with: it is Pillow's own <c>reduce</c> at whole ratios, and at others it is worked out by
/// hand here.
/// </summary>
public sealed class PillowAreaTests
{
    public static TheoryData<string> Images => ["420", "grey", "cmyk", "orientation-6", "png-rgb", "png-grey16", "png-1bit"];

    // Pillow's reduce multiplies by a reciprocal rounded down, which is exact for 2, 4 and 16 pixels, and not for 9.
    [Theory]
    [MemberData(nameof(Images))]
    public void AtAWholeRatioItIsPillowsReduce(string image)
    {
        var path = Saved(image);

        foreach (var (across, down) in new[] { (2, 2), (4, 4), (1, 2) })
        {
            var reduced = Pillow.Reduce(path, across, down);
            var average = Pillow.AreaAverage(path, reduced.Width, reduced.Height);

            Assert.Equal((reduced.Mode, reduced.Width, reduced.Height), (average.Mode, average.Width, average.Height));
            Assert.Equal(reduced.Samples, average.Samples);
        }
    }

    // Two thirds of a pixel and a third of the next: (0 + 0 + 100) / 3 and (100 + 255 + 255) / 3.
    [Fact]
    public void APixelInPartCountsInPart() => Assert.Equal([33, 203], Average(0, [0, 100, 255], 3, 2).Samples);

    [Fact]
    public void AHalfIsRoundedUp() => Assert.Equal([1], Average(0, [0, 1], 2, 1).Samples);

    // A colour counts by its alpha, so a transparent pixel's black doesn't darken the edge, and half an alpha counts half.
    [Theory]
    [InlineData(new ushort[] { 0, 0, 200, 255 }, new byte[] { 200, 128 })]
    [InlineData(new ushort[] { 90, 85, 30, 255 }, new byte[] { 45, 170 })]
    [InlineData(new ushort[] { 10, 0, 20, 0 }, new byte[] { 15, 0 })]
    public void AColourIsWeightedByItsAlpha(ushort[] pixels, byte[] expected)
    {
        var average = Average(4, pixels, 2, 1);

        Assert.Equal("LA", average.Mode);
        Assert.Equal(expected, average.Samples);
    }

    // A 16-bit grey's samples come high byte first, and nothing is lost: the average of 0x0102 and 0xFFFF.
    [Fact]
    public void SixteenBitsStaySixteen()
    {
        var average = Average(0, [0x0102, 0xFFFF], 2, 1, depth: 16);

        Assert.Equal("L;16", average.Mode);
        Assert.Equal([0x80, 0x81], average.Samples);
    }

    private static string Saved(string image) => image switch
    {
        "png-rgb" => GeneratedFiles.SaveAs(DownsamplingImages.RgbPng(), ".png", name: image),
        "png-grey16" => GeneratedFiles.SaveAs(DownsamplingImages.DeepGreyPng(), ".png", name: image),
        "png-1bit" => GeneratedFiles.SaveAs(DownsamplingImages.BlackAndWhitePng(), ".png", name: image),
        _ => TestImages.FilePath($"landscape-{image}.jpg"),
    };

    // The average of one row of pixels.
    private static RawImage Average(
        int type, ushort[] samples, int width, int newWidth, int depth = 8, [CallerMemberName] string name = "")
    {
        var png = new TestPngBuilder(width, 1, type, depth).Pixels(samples).Build();
        return Pillow.AreaAverage(GeneratedFiles.SaveAs(png, ".png", name: name), newWidth, 1);
    }
}
