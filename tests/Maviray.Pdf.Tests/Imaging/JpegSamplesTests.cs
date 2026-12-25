using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>A decoded JPEG's rows from its components' planes: upsampling (spec JD-03) and colours (JD-02).</summary>
public sealed class JpegSamplesTests
{
    [Theory]
    [InlineData(4, new byte[] { 0, 25, 75, 100 })]
    [InlineData(3, new byte[] { 0, 25, 75 })]
    public void HalfTheWidthIsInterpolated(int width, byte[] expected)
    {
        var samples = Grey(width, 1, new JpegPlane([0, 100], 2, 2, 1, 2, 1));

        Assert.Equal(expected, JpegDecoderTests.Rows(samples));
    }

    // Both axes' weights are applied before the one rounding: each axis rounded on its own gives other samples here.
    [Fact]
    public void HalfOfBothIsInterpolatedOnce()
    {
        var samples = Grey(4, 4, new JpegPlane([0, 90, 198, 32], 2, 2, 2, 2, 2));

        Assert.Equal(
            [
                0, 23, 68, 90,
                50, 56, 69, 76,
                149, 123, 72, 47,
                198, 157, 74, 32,
            ],
            JpegDecoderTests.Rows(samples));
    }

    [Fact]
    public void HalfTheHeightIsInterpolated()
    {
        var samples = Grey(2, 4, new JpegPlane([0, 8, 100, 9], 2, 2, 2, 1, 2));

        Assert.Equal([0, 8, 25, 8, 75, 9, 100, 9], JpegDecoderTests.Rows(samples));
    }

    [Theory]
    [InlineData(1, 1, 2, 2, new byte[] { 10, 20, 30, 40 })]
    [InlineData(3, 1, 5, 2, new byte[] { 10, 10, 10, 20, 20, 30, 30, 30, 40, 40 })]
    [InlineData(1, 3, 2, 4, new byte[] { 10, 20, 10, 20, 10, 20, 30, 40 })]
    [InlineData(4, 4, 5, 5, new byte[] { 10, 10, 10, 10, 20, 10, 10, 10, 10, 20, 10, 10, 10, 10, 20, 10, 10, 10, 10, 20, 30, 30, 30, 30, 40 })]
    [InlineData(4, 2, 5, 3, new byte[] { 10, 10, 10, 10, 20, 15, 15, 15, 15, 25, 25, 25, 25, 25, 35 })] // down only
    public void OtherStepsRepeat(int across, int down, int width, int height, byte[] expected)
    {
        var samples = Grey(width, height, new JpegPlane([10, 20, 30, 40], 2, 2, 2, across, down));

        Assert.Equal(expected, JpegDecoderTests.Rows(samples));
    }

    // The samples that fill the plane up to whole blocks aren't the image's.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void TheEdgeIsTheComponentsOwn(int step)
    {
        var plane = Enumerable.Range(0, 64).Select(i => (byte)(i % 8 < 3 && i / 8 < 3 ? 7 : 255)).ToArray();
        var samples = Grey(3 * step, 3 * step, new JpegPlane(plane, 8, 3, 3, step, step));

        Assert.All(JpegDecoderTests.Rows(samples), sample => Assert.Equal(7, sample));
    }

    [Theory]
    [InlineData(new byte[] { 76, 85, 255 }, new byte[] { 254, 0, 0 })]
    [InlineData(new byte[] { 255, 0, 0 }, new byte[] { 76, 255, 28 })]
    [InlineData(new byte[] { 128, 128, 128 }, new byte[] { 128, 128, 128 })]
    public void YCbCrBecomesRgb(byte[] stored, byte[] expected)
    {
        Assert.Equal(expected, JpegDecoderTests.Rows(Pixel(JpegColours.YCbCr, stored)));
        Assert.Equal(stored, JpegDecoderTests.Rows(Pixel(JpegColours.AsStored, stored)));
    }

    // Adobe stores CMYK inverted, and the conversion gives RGB: C, M and Y as stored are what is left of 255.
    [Fact]
    public void YcckBecomesCmykAsStored() =>
        Assert.Equal([1, 255, 255, 9], JpegDecoderTests.Rows(Pixel(JpegColours.Ycck, [76, 85, 255, 9])));

    // Chroma is upsampled before the colours are converted, each pixel from its own.
    [Fact]
    public void EachPixelIsConvertedFromItsOwnChroma()
    {
        var samples = new JpegSamples(2, 1, JpegColours.YCbCr, [
            new JpegPlane([76, 128], 2, 2, 1, 1, 1),
            new JpegPlane([85, 128], 2, 2, 1, 1, 1),
            new JpegPlane([255, 128], 2, 2, 1, 1, 1),
        ]);

        Assert.Equal([254, 0, 0, 128, 128, 128], JpegDecoderTests.Rows(samples));
    }

    // Along each axis Y has the frame's largest factor for the smallest of the chroma's, and at most 2 (spec JE-01).
    [Theory]
    [InlineData("11 11 11", 1, 1)]
    [InlineData("21 11 11", 2, 1)]
    [InlineData("12 11 11", 1, 2)]
    [InlineData("22 11 11", 2, 2)]
    [InlineData("41 11 11", 2, 1)]
    [InlineData("31 11 11", 2, 1)]
    [InlineData("22 21 12", 2, 2)]
    [InlineData("11 22 22", 1, 1)]
    [InlineData("22 11 11", 1, 1, 0)] // RGB
    [InlineData("22 11 11 22", 1, 1, 2)] // YCCK
    [InlineData("11 11 11 11", 1, 1)]
    [InlineData("22", 1, 1)]
    public void LumaFactorsFollowTheChroma(string factors, int horizontal, int vertical, int transform = -1)
    {
        var encoder = new TestJpegEncoder(20, 20, [.. factors.Split(' ').Select((pair, i) => ((byte)(i + 1), pair[0] - '0', pair[1] - '0'))]);
        if (transform >= 0)
        {
            encoder.Adobe((byte)transform);
        }

        Assert.Equal((horizontal, vertical), JpegDecoderTests.Decoded(encoder.Build()).LumaFactors);
    }

    private static JpegSamples Grey(int width, int height, JpegPlane plane) => new(width, height, JpegColours.AsStored, [plane]);

    private static JpegSamples Pixel(JpegColours colours, byte[] stored) =>
        new(1, 1, colours, [.. stored.Select(sample => new JpegPlane([sample], 1, 1, 1, 1, 1))]);
}
