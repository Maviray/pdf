using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>The quantization tables of each quality (spec JE-02, P4.7 plan, ruling 7).</summary>
public sealed class JpegQuantizersTests
{
    // T.81, Tables K.1 and K.2, row by row.
    private static readonly int[] Luminance =
    [
        16, 11, 10, 16, 24, 40, 51, 61,
        12, 12, 14, 19, 26, 58, 60, 55,
        14, 13, 16, 24, 40, 57, 69, 56,
        14, 17, 22, 29, 51, 87, 80, 62,
        18, 22, 37, 56, 68, 109, 103, 77,
        24, 35, 55, 64, 81, 104, 113, 92,
        49, 64, 78, 87, 103, 121, 120, 101,
        72, 92, 95, 98, 112, 100, 103, 99,
    ];

    private static readonly int[] Chrominance =
    [
        17, 18, 24, 47, 99, 99, 99, 99,
        18, 21, 26, 66, 99, 99, 99, 99,
        24, 26, 56, 99, 99, 99, 99, 99,
        47, 66, 99, 99, 99, 99, 99, 99,
        .. Enumerable.Repeat(99, 32),
    ];

    [Fact]
    public void FiftyIsAnnexKsTables()
    {
        Assert.Equal(ExactDct.Zigzag.Select(place => Luminance[place]), JpegQuantizers.Luminance(50).Select(entry => (int)entry));
        Assert.Equal(ExactDct.Zigzag.Select(place => Chrominance[place]), JpegQuantizers.Chrominance(50).Select(entry => (int)entry));
    }

    [Fact]
    public void TheQualityScalesEachEntry()
    {
        Assert.Equal([5, 3, 4, 4, 4, 3, 5, 4], JpegQuantizers.Luminance(85)[..8]);
        Assert.Equal(41, JpegQuantizers.Luminance(49)[ExactDct.Zigzag.ToList().IndexOf(5)]);
        Assert.All(JpegQuantizers.Luminance(1).Concat(JpegQuantizers.Chrominance(1)), entry => Assert.Equal(255, entry));
        Assert.Equal([1, 2], JpegQuantizers.Luminance(99).Distinct().Order().ToArray());
        Assert.All(JpegQuantizers.Luminance(100).Concat(JpegQuantizers.Chrominance(100)), entry => Assert.Equal(1, entry));
    }
}
