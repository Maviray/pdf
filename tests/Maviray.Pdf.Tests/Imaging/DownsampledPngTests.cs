using System.IO.Compression;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Writer;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>PNGs scaled down (P4 image downsampling spec, DS-05 and DS-06): their streams, and the limit on memory.</summary>
public sealed class DownsampledPngTests
{
    [Theory]
    [MemberData(nameof(PngSamplesTests.Kinds), MemberType = typeof(PngSamplesTests))]
    public void APngIsScaled(int type, int depth, bool interlaced, bool transparency)
    {
        var builder = PngSamplesTests.Builder(type, depth, interlaced, transparency);
        var (colours, alphas, format) = PngSamplesTests.Expanded(builder, depth, transparency);
        var image = PngImage.Read(builder.Build());
        foreach (var profile in new[] { null, new PdfReference(7) })
        {
            var streams = image.Downsampled(10, 6, 85, profile, out var problem);

            Assert.Null(problem);
            Assert.NotNull(streams);
            var space = profile is not null ? "[/ICCBased 7 0 R]" : format.Channels == 1 ? "/DeviceGray" : "/DeviceRGB";
            Assert.Equal(Dictionary(10, 6, space, 8 * format.ColourBytes), Serialized.Of(streams.Colours.Dictionary));
            Assert.Null(streams.Colours.EncodedWith);
            var (colour, mask) = AreaScalerTests.Scaled(colours, alphas, (builder.Width, builder.Height), (10, 6), format);
            Assert.Equal(colour, AreaScalerTests.Samples(streams.Colours.Data.ToArray(), format.ColourBytes));
            Assert.Equal(image.HasSoftMask, streams.Mask is not null);
            if (streams.Mask is { } soft)
            {
                Assert.Equal(Dictionary(10, 6, "/DeviceGray", 8 * format.MaskBytes), Serialized.Of(soft.Dictionary));
                Assert.Equal(mask!, AreaScalerTests.Samples(soft.Data.ToArray(), format.MaskBytes));
            }
        }
    }

    [Theory]
    [InlineData(4_000, 1, 10, 1)]
    [InlineData(1, 4_000, 1, 10)]
    [InlineData(4_000, 3, 1, 1)]
    public void OnePixelIsTheLeast(int width, int height, int newWidth, int newHeight)
    {
        var image = PngImage.Read(PngSamplesTests.Builder(6, 8, interlaced: false, transparency: false, width, height).Build());

        var streams = image.Downsampled(newWidth, newHeight, 85, null, out _);

        Assert.Equal(3 * newWidth * newHeight, streams!.Colours.Data.Length);
        Assert.Equal(newWidth * newHeight, streams.Mask!.Data.Length);
    }

    // DS-06: at 1 bit it takes 11 MB. Its samples as RGB are 270,750,000 bytes, a stored row and two rows of sums 61,800, and
    // the new image and its compressed copy 60,000.
    [Fact]
    public void AnImageOverTheLimitHasItsReason()
    {
        var image = PngImage.Read(new TestPngBuilder(9_500, 9_500, 3, 1).Palette((1, 2, 3), (4, 5, 6)).Build());
        var before = GC.GetAllocatedBytesForCurrentThread();

        Assert.Null(image.Downsampled(100, 100, 85, null, out var problem));

        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 1 << 16);
        Assert.Equal("it would take 270,871,800 bytes to decode and scale, more than the 268,435,456 the library allows", problem);
    }

    [Fact]
    public void AnImageUnderTheLimitIsScaled()
    {
        var image = PngImage.Read(new TestPngBuilder(9_000, 9_000, 3, 1).Palette((1, 2, 3), (4, 5, 6)).Build());

        var streams = image.Downsampled(100, 100, 85, null, out var problem);

        Assert.Null(problem);
        Assert.All(streams!.Colours.Data.ToArray().Chunk(3), pixel => Assert.Equal([1, 2, 3], pixel));
    }

    // A logo of one colour on transparent black. Where a new pixel is hidden, its colour is the average of colours that were
    // filled in (IM-13).
    [Theory]
    [InlineData(6)]
    [InlineData(3)]
    public void AScaledLogoHasNoFringe(int type)
    {
        const int Side = 64;
        ushort[] logo = type == 3 ? [1] : [200, 30, 60, 255];
        var pixels = Enumerable.Range(0, Side * Side).SelectMany(i => (i % Side) is > 20 and < 41 && (i / Side) is > 9 and < 50
            ? logo
            : new ushort[logo.Length]);
        var builder = new TestPngBuilder(Side, Side, type, 8).Pixels([.. pixels]);
        var image = PngImage.Read((type == 3 ? builder.Palette((0, 0, 0), (200, 30, 60)).Transparency(0) : builder).Build());

        var streams = image.Downsampled(24, 24, 85, null, out _)!;

        Assert.Contains((byte)0, streams.Mask!.Data.ToArray());
        Assert.All(streams.Colours.Data.ToArray().Chunk(3), pixel => Assert.Equal([200, 30, 60], pixel));
    }

    // P4.8 plan, ruling 6: the samples expanded, a stored row and two rows of sums, and the new image twice.
    // Filling in the hidden colours takes a byte a pixel more, which the limit doesn't count (DS-06).
    [Theory]
    [InlineData(0, 1, false)]
    [InlineData(0, 16, true)]
    [InlineData(2, 8, false)]
    [InlineData(2, 16, true)]
    [InlineData(3, 1, true)]
    [InlineData(3, 8, false)]
    [InlineData(4, 8, false)]
    [InlineData(6, 8, false)]
    [InlineData(6, 16, false)]
    public void WhatIsAllocatedIsCounted(int type, int depth, bool transparency)
    {
        var image = PngImage.Read(PngSamplesTests.Builder(type, depth, interlaced: false, transparency, 800, 600).Build());
        var (channels, bytes) = (type is 0 or 4 ? 1 : 3, depth == 16 ? 2 : 1);
        var (mask, sums) = image.HasSoftMask ? (type >= 4 ? bytes : 1, (2 * channels) + 1) : (0, channels);
        var pixel = (channels * bytes) + mask;
        var counted = (800 * 600 * pixel) + (800 * 2 * (channels + Math.Min(mask, 1))) + (2 * 500 * 8 * sums) + (2 * 500 * 400 * pixel)
            + (image.HasSoftMask ? 800 * 600 : 0);
        using var file = new PdfFileWriter(new MemoryStream(), new PdfWriterOptions { CompressionLevel = CompressionLevel.Optimal });
        _ = image.Downsampled(500, 400, 85, null, out _)!.Encoded(file);
        var before = GC.GetAllocatedBytesForCurrentThread();

        var streams = image.Downsampled(500, 400, 85, null, out _)!.Encoded(file);

        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, streams.Length, counted + 300_000);
    }

    private static string Dictionary(int width, int height, string space, int bits) =>
        $"<</Type /XObject /Subtype /Image /Width {width} /Height {height} /ColorSpace {space} /BitsPerComponent {bits}>>";
}
