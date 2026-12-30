using System.Runtime.CompilerServices;
using Maviray.Pdf.Tests.Imaging;
using Xunit.Sdk;

namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// <see cref="Pillow.Samples"/> (P4 image formats spec, RG-02; P4.15 plan, ruling 6), which the image formats sampler's images
/// are compared with: what the script works out from a file itself is worked out by hand here, and the rest is Pillow's reading.
/// </summary>
public sealed class PillowSamplesTests
{
    // Of 31 and of 63 levels: 4 is 32.9 and 20 is 80.95, which Pillow cuts off to 32 and 80. The file has its rows from the
    // bottom.
    [Fact]
    public void ABmpOf16BitsIsRounded()
    {
        var bmp = new TestBmpBuilder(3, 2, 16).Masks(0xF800, 0x07E0, 0x001F)
            .Values((4 << 11) | (20 << 5) | 27, (31 << 11) | (63 << 5), 1, 0, 0, 31).Build();

        var samples = Pillow.Samples(Saved(bmp, ".bmp"));

        Assert.Equal(("RGB", 3, 2), (samples.Mode, samples.Width, samples.Height));
        Assert.Equal([33, 81, 222, 255, 255, 0, 0, 0, 8, 0, 0, 0, 0, 0, 0, 0, 0, 255], samples.Samples);
    }

    // 50, 100 and 1 of 200 are 63.75, 127.5 and 1.275 of 255. A colour brighter than its alpha is full, and one under 0 is lost.
    [Fact]
    public void AMultipliedAlphaIsDividedOut()
    {
        var tiff = new TestTiffBuilder().Page(4, 1, 8, 2, 50, 100, 1, 200, 30, 10, 200, 100, 7, 7, 7, 0, 1, 2, 3, 255).Extra(1).Build();

        var samples = Pillow.Samples(Saved(tiff, ".tif"));

        Assert.Equal(("RGBA", 4, 1), (samples.Mode, samples.Width, samples.Height));
        Assert.Equal([64, 128, 1, 200, 77, 26, 255, 100, 0, 0, 0, 0, 1, 2, 3, 255], samples.Samples);
    }

    // Pillow fills the canvas around the frame with the first colour, opaque.
    [Fact]
    public void AroundAGifsFrameIsTransparent()
    {
        var gif = new TestGifBuilder(2, 1, (255, 0, 0), (0, 160, 40)).Canvas(4, 2).At(1, 1).Pixels(1, 0).Build();

        var samples = Pillow.Samples(Saved(gif, ".gif"));

        Assert.Equal(("RGBA", 4, 2), (samples.Mode, samples.Width, samples.Height));
        Assert.Equal([0, 0, 0, 0, 0, 255, 255, 0], samples.Samples.Where((_, i) => i % 4 == 3));
        Assert.Equal([0, 160, 40, 255, 255, 0, 0, 255], samples.Samples[20..28]);
    }

    [Theory]
    [InlineData("lzw.tif", 1)]
    [InlineData("grey16.tif", 1)]
    [InlineData("palette.tif", 1)]
    [InlineData("cmyk.tif", 1)]
    [InlineData("scan.tif", 1)]
    [InlineData("scan.tif", 2)]
    [InlineData("scan.tif", 3)]
    public void AnyOtherFileIsAsPillowReadsIt(string name, int page)
    {
        var path = Saved(FormatImages.Of(name), $"-{page}-{name}");

        var (expected, samples) = (Pillow.ReadPage(path, page), Pillow.Samples(path, page));

        Assert.Equal((expected.Mode, expected.Width, expected.Height), (samples.Mode, samples.Width, samples.Height));
        Assert.Equal(expected.Samples, samples.Samples);
    }

    // What it would get wrong, it refuses: 16 bits without masks, and a multiplied alpha in LZW.
    [Fact]
    public void WhatItCantWorkOutIsRefused()
    {
        var bmp = new TestBmpBuilder(1, 1, 16).Values(0).Build();
        var tiff = new TestTiffBuilder().Page(1, 1, 8, 2, 1, 2, 3, 4).Extra(1).Compression(5).Build();

        Assert.Contains("only one with a header", Refusal(Saved(bmp, ".bmp")), StringComparison.Ordinal);
        Assert.Contains("only uncompressed", Refusal(Saved(tiff, ".tif")), StringComparison.Ordinal);

        static string Refusal(string path) => Assert.ThrowsAny<XunitException>(() => Pillow.Samples(path)).Message;
    }

    [Fact]
    public void AreaAverageTakesAPage()
    {
        var tiff = new TestTiffBuilder().Page(2, 1, 8, 1, 10, 20).Page(2, 1, 8, 1, 100, 201).Build();
        var path = Saved(tiff, ".tif");

        Assert.Equal([15], Pillow.AreaAverage(path, 1, 1).Samples);
        Assert.Equal([151], Pillow.AreaAverage(path, 1, 1, page: 2).Samples);
    }

    private static string Saved(byte[] file, string suffix, [CallerMemberName] string name = "") =>
        GeneratedFiles.SaveAs(file, suffix, name: name);
}
