using System.Buffers.Binary;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Writer;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>JPEGs scaled down (P4 image downsampling spec, DS-04 and DS-06): decoded, averaged and encoded again.</summary>
public sealed class DownsampledJpegTests
{
    // Against the exact average of the file's own samples. Where the chroma is subsampled only Y is compared, as the new
    // file's chroma is coarser than the average's.
    [Theory]
    [InlineData("texture-444.jpg", false)]
    [InlineData("texture-420.jpg", true)]
    [InlineData("texture-422-restarts.jpg", true)]
    [InlineData("texture-progressive.jpg", true)]
    [InlineData("grey.jpg", false)]
    [InlineData("extended.jpg", true)]
    [InlineData("texture-cmyk-progressive.jpg", false)]
    public void AJpegIsScaled(string name, bool subsampled)
    {
        var image = JpegImage.Read(TestImages.Bytes(name));
        var stored = JpegDecoderTests.Rows(JpegDecoderTests.Decoded(TestImages.Bytes(name)));
        foreach (var divisor in new[] { 2, 3 })
        {
            var (width, height) = ((image.PixelWidth + divisor - 1) / divisor, (image.PixelHeight + divisor - 1) / divisor);

            var streams = image.Downsampled(width, height, 100, null, out var problem);

            Assert.Null(problem);
            Assert.NotNull(streams);
            Assert.Null(streams.Mask);
            Assert.Equal(new PdfName("DCTDecode"), streams.Colours.EncodedWith);
            var space = image.Components switch { 1 => "/DeviceGray", 3 => "/DeviceRGB", _ => "/DeviceCMYK" };
            Assert.Equal(Dictionary(width, height, space, image.Components), Serialized.Of(streams.Colours.Dictionary));
            var scaled = JpegDecoderTests.Decoded(streams.Colours.Data.ToArray());
            Assert.Equal((width, height, image.Components), (scaled.Width, scaled.Height, scaled.Channels));
            var expected = AreaScalerTests.Scaled(
                [.. stored.Select(sample => (ushort)sample)],
                null,
                (image.PixelWidth, image.PixelHeight),
                (width, height),
                new SampleFormat(image.Components, 1, 0)).Colour;
            int[] actual = [.. JpegDecoderTests.Rows(scaled).Select(sample => (int)sample)];
            Assert.InRange(subsampled ? Difference(Luma(expected), Luma(actual)) : Difference(expected, actual), 0, 1);
        }
    }

    [Theory]
    [InlineData("texture-420.jpg", 0x22)]
    [InlineData("texture-progressive.jpg", 0x22)]
    [InlineData("texture-422-restarts.jpg", 0x21)]
    [InlineData("texture-444.jpg", 0x11)]
    [InlineData("texture-cmyk-progressive.jpg", 0x11)]
    [InlineData("grey.jpg", 0x11)]
    public void ItsChromaKeepsItsFactors(string name, int factors)
    {
        var frame = Segment(Scaled(TestImages.Bytes(name), 85), 0xC0);

        Assert.Equal(factors, frame[7]);
    }

    [Fact]
    public void AnRgbJpegLosesItsColorTransform()
    {
        var image = JpegImage.Read(TestImages.Bytes("rgb-ids.jpg"));

        Assert.EndsWith("/BitsPerComponent 8 /DecodeParms <</ColorTransform 0>>>>", Serialized.Of(image.AsItIs(null).Colours.Dictionary), StringComparison.Ordinal);
        var streams = image.Downsampled(20, 10, 85, null, out _);
        Assert.Equal(Dictionary(20, 10, "/DeviceRGB", 3), Serialized.Of(streams!.Colours.Dictionary));
        Assert.Equal(JpegColours.YCbCr, JpegImage.Read(streams.Colours.Data.ToArray()).Colours);
    }

    // The Adobe marker's transform, its last byte, is 0: CMYK as it is, though the file's is YCCK.
    [Fact]
    public void ACmykJpegKeepsItsDecode()
    {
        var image = JpegImage.Read(TestImages.Bytes("texture-cmyk-progressive.jpg"));

        var streams = image.Downsampled(20, 10, 85, new PdfReference(7), out _);

        Assert.Equal(Dictionary(20, 10, "[/ICCBased 7 0 R]", 4), Serialized.Of(streams!.Colours.Dictionary));
        Assert.Equal([.. "Adobe"u8, 0, 100, 0, 0, 0, 0, 0], Segment(streams.Colours.Data.ToArray(), 0xEE));
    }

    [Fact]
    public void AProfileIsKept()
    {
        var image = JpegImage.Read(TestImages.Bytes("texture-420.jpg"));

        Assert.Equal(Dictionary(20, 10, "[/ICCBased 9 0 R]", 3), Serialized.Of(image.Downsampled(20, 10, 85, new PdfReference(9), out _)!.Colours.Dictionary));
    }

    [Theory]
    [InlineData(30)]
    [InlineData(90)]
    public void TheQualityIsTheSettings(int quality)
    {
        var tables = Segment(Scaled(TestImages.Bytes("texture-420.jpg"), quality), 0xDB);

        Assert.Equal(
            [0, .. JpegQuantizers.Luminance(quality).Select(entry => (byte)entry), 1, .. JpegQuantizers.Chrominance(quality).Select(entry => (byte)entry)],
            tables);
    }

    [Theory]
    [InlineData(4_000, 1, 10, 1)]
    [InlineData(1, 4_000, 1, 10)]
    [InlineData(4_000, 3, 1, 1)]
    public void OnePixelIsTheLeast(int width, int height, int newWidth, int newHeight)
    {
        var image = JpegImage.Read(JpegEncoder.Encode(Smooth(width, height, 3), width, height, 3, (2, 2), 85));

        var scaled = JpegDecoderTests.Decoded(image.Downsampled(newWidth, newHeight, 85, null, out _)!.Colours.Data.ToArray());

        Assert.Equal((newWidth, newHeight), (scaled.Width, scaled.Height));
    }

    // DS-06: decoding takes 268,304,384 bytes. Two rows of samples and two of sums take 65,152, the new image 1,000,000, the
    // encoder's coefficients 2,032,128, and its file twice 2,000,000. Alone, the decoder finds the data too short.
    [Fact]
    public void AnImageOverTheLimitHasItsReason()
    {
        var image = JpegImage.Read(new TestJpegBuilder().Tables().Frame(16_384, 16_376, 1).Scan(1, 2, 3).End().Build());
        Assert.Null(JpegDecoder.Decode(image, out var alone));
        Assert.StartsWith("its data is too short", alone, StringComparison.Ordinal);

        Assert.Null(image.Downsampled(1_000, 1_000, 85, null, out var problem));

        Assert.Equal("it would take 273,401,664 bytes to decode and scale, more than the 268,435,456 the library allows", problem);
    }

    // P4.8 plan, ruling 6: the decoder's blocks, two stored rows and two rows of sums, the new image, the encoder's
    // coefficients, 2 bytes each at 4:4:4 for sides rounded up to 16, and its file twice.
    [Theory]
    [InlineData("grey", 1, 7_500, 64)]
    [InlineData("4:4:4", 3, 3 * 7_500, 64)]
    [InlineData("4:2:0", 3, 7_600 + (2 * 1_900), 64)]
    [InlineData("CMYK", 4, 4 * 7_500, 64)]
    [InlineData("progressive", 3, 3 * 7_500, 200)]
    public void WhatIsAllocatedIsCounted(string kind, int channels, int blocks, int blockBytes)
    {
        var factors = kind == "4:2:0" ? (2, 2) : (1, 1);
        var image = JpegImage.Read(kind == "progressive"
            ? new TestJpegEncoder(800, 600, (1, 1, 1), (2, 1, 1), (3, 1, 1)).Frame(0xC2).Scan([0, 1, 2], 0, 0).Scan([0], 1, 63).Scan([1], 1, 63).Scan([2], 1, 63).Build()
            : JpegEncoder.Encode(Smooth(800, 600, channels), 800, 600, channels, factors, 85));
        var counted = (blocks * blockBytes) + (3 * 800 * channels) + (2 * 500 * 8 * channels) + (3 * 500 * 400 * channels) + (2 * 512 * 400 * channels);
        _ = image.Downsampled(500, 400, 85, null, out _);
        var before = GC.GetAllocatedBytesForCurrentThread();

        var streams = image.Downsampled(500, 400, 85, null, out var problem);

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Null(problem);
        Assert.InRange(allocated, streams!.Length, counted + 300_000);
        Assert.True(allocated > counted / 2, $"{allocated} bytes of {counted} counted.");
    }

    [Fact]
    public void ADamagedJpegHasTheDecodersReason()
    {
        var image = JpegImage.Read(JpegDamageTests.WithScanData(new TestJpegEncoder(24, 24, (1, 1, 1)).Build(), "1111"));

        Assert.Null(image.Downsampled(4, 4, 85, null, out var problem));

        Assert.Null(JpegDecoder.Decode(image, out var reason));
        Assert.NotNull(reason);
        Assert.Equal(reason, problem);
    }

    private static byte[] Scaled(byte[] file, int quality)
    {
        var image = JpegImage.Read(file);
        return image.Downsampled(image.PixelWidth / 2, image.PixelHeight / 2, quality, null, out _)!.Colours.Data.ToArray();
    }

    private static string Dictionary(int width, int height, string space, int components) =>
        $"<</Type /XObject /Subtype /Image /Width {width} /Height {height} /ColorSpace {space} /BitsPerComponent 8" +
        (components == 4 ? " /Decode [1 0 1 0 1 0 1 0]>>" : ">>");

    /// <summary>The payload of the first segment with <paramref name="marker"/>.</summary>
    internal static byte[] Segment(byte[] file, byte marker)
    {
        var at = file.AsSpan().IndexOf((ReadOnlySpan<byte>)[0xFF, marker]);
        return file.AsSpan(at + 4, BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(at + 2)) - 2).ToArray();
    }

    internal static byte[] Smooth(int width, int height, int channels) =>
        [.. Enumerable.Range(0, width * height * channels).Select(i => (byte)((((i / channels) % width) + (i / channels / width) + (40 * (i % channels))) % 200))];

    private static int[] Luma(int[] rgb) => [.. rgb.Chunk(3).Select(pixel => ((299 * pixel[0]) + (587 * pixel[1]) + (114 * pixel[2]) + 500) / 1_000)];

    private static double Difference(int[] expected, int[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        return expected.Zip(actual, (one, other) => Math.Abs(one - other)).Average();
    }
}
