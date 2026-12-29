using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Validation;
using Maviray.Pdf.Tests.Writer;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// JPEG pages of a TIFF whose data the PDF can't hold as it is (P4 image formats spec, TF-05): what they are written as. Each
/// page here is in tiles or has an alpha, so none of them can keep its data.
/// </summary>
public sealed class TiffLossyImageTests(ITestOutputHelper output)
{
    private const int White = 0;
    private const int Black = 1;
    private const int Rgb = 2;
    private const int Cmyk = 5;
    private const int YCbCr = 6;

    private const int Width = 45;
    private const int Height = 37;
    private const int Side = 48;

    [Theory]
    [InlineData(White, 1, 1, "DeviceGray")]
    [InlineData(Black, 1, 1, "DeviceGray")]
    [InlineData(Rgb, 1, 1, "DeviceRGB")]
    [InlineData(Cmyk, 1, 1, "DeviceCMYK")]
    [InlineData(YCbCr, 1, 1, "DeviceRGB")]
    [InlineData(YCbCr, 2, 1, "DeviceRGB")]
    [InlineData(YCbCr, 1, 2, "DeviceRGB")]
    [InlineData(YCbCr, 2, 2, "DeviceRGB")]
    public void ItIsWrittenAsAJpeg(int photometric, int across, int down, string colourSpace)
    {
        const string Entries = "/Type /XObject /Subtype /Image /Width 45 /Height 37 /ColorSpace";
        var channels = photometric switch { Cmyk => 4, Rgb or YCbCr => 3, _ => 1 };
        var image = TiffImage.Read(
            TestTiffJpegs.InParts(Width, Height, photometric, channels, Side, Side, Smooth, (across, down)).Build());

        var streams = image.AsItIs(null);

        Assert.Equal($"<<{Entries} /{colourSpace} /BitsPerComponent 8>>", Serialized.Of(streams.Colours.Dictionary));
        Assert.Equal(new PdfName("DCTDecode"), streams.Colours.EncodedWith);
        Assert.Null(streams.Mask);
        var jpeg = streams.Colours.Data.ToArray();
        var segments = JpegEncoderTests.Segments(jpeg).ToDictionary(segment => segment.Marker, segment => segment.Payload);
        Assert.Equal(JpegQuantizers.Luminance(90).Select(entry => (byte)entry), segments[0xDB].Skip(1).Take(64));
        Assert.Equal((channels, (across << 4) | down), (segments[0xC0][5], segments[0xC0][7]));
        AssertNear(image.Decode().Colour, JpegDecoderTests.Rows(JpegDecoderTests.Decoded(jpeg)), 3);
        Assert.StartsWith(
            $"<<{Entries} [/ICCBased 7 0 R] ",
            Serialized.Of(image.AsItIs(new PdfReference(7)).Colours.Dictionary),
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void AnAlphaIsASoftMask(int kind)
    {
        TiffImage Of(Func<int, int, int> alpha) => TiffImage.Read(TestTiffJpegs.InParts(
            Width, Height, Rgb, 4, Width, Height,
            (x, y, channel) => channel == 3 ? alpha(x, y) : Smooth(x, y, channel)).Extra(kind).Build());
        var image = Of((x, y) => (5 * x) + y);
        var opaque = Of((_, _) => 255);

        var streams = image.AsItIs(null);

        Assert.True(image.HasSoftMask);
        Assert.Equal(new PdfName("DCTDecode"), streams.Colours.EncodedWith);
        Assert.Equal(
            "<</Type /XObject /Subtype /Image /Width 45 /Height 37 /ColorSpace /DeviceGray /BitsPerComponent 8>>",
            Serialized.Of(streams.Mask!.Dictionary));
        Assert.Null(streams.Mask.EncodedWith);
        Assert.Equal(image.Decode().Mask, streams.Mask.Data.ToArray());
        Assert.False(opaque.HasSoftMask);
        Assert.Null(opaque.AsItIs(null).Mask);
    }

    // A light square with pure blue under alpha 0 around it. Its edges lie between two blocks of the tiles' JPEGs, which are clean
    // there, and inside those of the page's own.
    [Fact]
    public void TransparentEdgesStayClean()
    {
        const int Whole = 80;
        const int Light = 200;
        static bool IsInSquare(int x, int y) => x is >= 36 and < 52 && y is >= 36 and < 52;
        var image = TiffImage.Read(TestTiffJpegs.InParts(
            Whole, Whole, Rgb, 4, 36, 36,
            (x, y, channel) => IsInSquare(x, y) ? (channel == 3 ? 255 : Light) : channel == 2 ? 255 : 0).Extra(2).Build());

        foreach (var streams in new[] { image.AsItIs(null), image.Downsampled(60, 60, 85, null, out _)! })
        {
            var colours = JpegDecoderTests.Rows(JpegDecoderTests.Decoded(streams.Colours.Data.ToArray()));
            var mask = streams.Mask!.Data.ToArray();
            var worst = Enumerable.Range(0, colours.Length).Max(i => Math.Abs(colours[i] - Light) * mask[i / 3] / 255);
            output.WriteLine($"{Math.Sqrt(mask.Length)} pixels a side: {worst} at most from the square's");
            Assert.Contains((byte)255, mask);
            Assert.InRange(worst, 0, 8);
        }
    }

    // A gradient: from pixel to pixel it changes by as much beside a joint of two tiles as anywhere else.
    [Theory]
    [InlineData(YCbCr, 2)]
    [InlineData(YCbCr, 1)]
    [InlineData(Rgb, 1)]
    public void TilesMeetWithoutASeam(int photometric, int factor)
    {
        const int Across = 160;
        const int Down = 128;
        const int Tile = 32;
        var image = TiffImage.Read(TestTiffJpegs.InParts(
            Across, Down, photometric, 3, Tile, Tile, (x, y, channel) => 20 + ((3 - channel) * x / 3) + (y / 4), (factor, factor)).Build());

        foreach (var (width, height) in new[] { (Across, Down), (Across * 5 / 8, Down * 5 / 8) })
        {
            var streams = width == Across ? image.AsItIs(null) : image.Downsampled(width, height, 90, null, out _)!;
            var pixels = JpegDecoderTests.Rows(JpegDecoderTests.Decoded(streams.Colours.Data.ToArray()));
            var (beside, elsewhere) = (0, 0);
            for (var i = 0; i < pixels.Length; i++)
            {
                var (x, y) = (i / 3 % width, i / 3 / width);
                foreach (var (place, step) in new[] { (x, 3), (y, 3 * width) })
                {
                    if (place == 0)
                    {
                        continue;
                    }

                    var difference = Math.Abs(pixels[i] - pixels[i - step]);
                    var isBeside = place * Across / width % Tile is 0 or 1 or (Tile - 1);
                    (beside, elsewhere) = isBeside ? (Math.Max(beside, difference), elsewhere) : (beside, Math.Max(elsewhere, difference));
                }
            }

            output.WriteLine($"{width} by {height}: {beside} at most beside a joint, {elsewhere} elsewhere");
            Assert.InRange(elsewhere, 1, 12);
            Assert.InRange(beside, 0, elsewhere + 1);
        }
    }

    [Fact]
    public void ExactPixelsKeepsItsSamples()
    {
        var file = TestTiffJpegs.InParts(
            Width, Height, Rgb, 4, Width, Height, (x, y, channel) => channel == 3 ? (5 * x) + y : Smooth(x, y, channel)).Extra(2).Build();
        var image = TiffImage.Read(file);
        var (colour, mask) = image.Decode();
        int[] samples = [.. Enumerable.Range(0, Width * Height).SelectMany(i => (int[])[.. colour[(3 * i)..(3 * (i + 1))], mask![i]])];
        var stored = TiffImage.Read(new TestTiffBuilder().Page(Width, Height, 8, Rgb, samples).Extra(2).Build());

        var exact = image.WithExactPixels;

        AssertEqual(stored.AsItIs(null), exact.AsItIs(null));
        AssertEqual(stored.Downsampled(20, 17, 85, null, out _)!, exact.Downsampled(20, 17, 85, null, out _)!);
        Assert.Equal(new PdfName("DCTDecode"), image.AsItIs(null).Colours.EncodedWith);
        Assert.Equal(image.Digest, exact.Digest);

        static void AssertEqual(ImageStreams expected, ImageStreams actual)
        {
            foreach (var (one, other) in new[] { (expected.Colours, actual.Colours), (expected.Mask!, actual.Mask!) })
            {
                Assert.Equal(Serialized.Of(one.Dictionary), Serialized.Of(other.Dictionary));
                Assert.Equal(one.Data.ToArray(), other.Data.ToArray());
                Assert.Null(other.EncodedWith);
            }
        }
    }

    [Fact]
    public void ASideOver65535IsWrittenWithoutLoss()
    {
        TiffImage Of(int height) => TiffImage.Read(TestTiffJpegs.Page(8, height, Black, 1).Tiles(16, 32_768)
            .Segments([.. Enumerable.Repeat(new TestJpegEncoder(16, 32_768, (1, 1, 1)).Build(), 2)]).Build());
        var (most, over) = (Of(65_535), Of(65_536));

        Assert.Equal("DCTDecode", most.AsItIs(null).Colours.EncodedWith?.Value);
        Assert.Null(over.AsItIs(null).Colours.EncodedWith);
        Assert.Equal(over.Decode().Colour, over.AsItIs(null).Colours.Data.ToArray());
        Assert.Null(over.Downsampled(4, 65_536, 85, null, out _)!.Colours.EncodedWith);
        Assert.Equal("DCTDecode", over.Downsampled(4, 65_535, 85, null, out _)!.Colours.EncodedWith?.Value);
    }

    [Theory]
    [InlineData(YCbCr, "RGB")]
    [InlineData(Cmyk, "CMYK")]
    [InlineData(White, "L")]
    public void ItIsScaledToAJpeg(int photometric, string mode)
    {
        const int Across = 480;
        const int Down = 360;
        var name = photometric switch { YCbCr => "landscape-444.jpg", Cmyk => "landscape-cmyk.jpg", _ => "landscape-grey.jpg" };
        var landscape = JpegDecoderTests.Decoded(TestImages.Bytes(name));
        var rows = JpegDecoderTests.Rows(landscape);
        var channels = landscape.Channels;
        Assert.Equal((Across, Down), (landscape.Width, landscape.Height));
        int Sample(int x, int y, int channel) =>
            rows[(((Math.Min(y, Down - 1) * Across) + Math.Min(x, Across - 1)) * channels) + channel];
        var file = TestTiffJpegs.InParts(Across, Down, photometric, channels, 128, 128, Sample, (2, 2)).Build();
        var expected = Pillow.Reduce(GeneratedFiles.SaveAs(file, $"-{mode}.tif"), 2, 2);

        var streams = TiffImage.Read(file).Downsampled(Across / 2, Down / 2, 85, null, out var problem)!;

        Assert.Null(problem);
        Assert.Null(streams.Mask);
        Assert.Equal(mode, expected.Mode);
        Assert.Equal(new PdfName("DCTDecode"), streams.Colours.EncodedWith);
        var jpeg = streams.Colours.Data.ToArray();
        var segments = JpegEncoderTests.Segments(jpeg).ToDictionary(segment => segment.Marker, segment => segment.Payload);
        Assert.Equal(JpegQuantizers.Luminance(85).Select(entry => (byte)entry), segments[0xDB].Skip(1).Take(64));
        Assert.Equal(photometric == YCbCr ? 0x22 : 0x11, segments[0xC0][7]);
        AssertNear(expected.Samples, JpegDecoderTests.Rows(JpegDecoderTests.Decoded(jpeg)), 4);
    }

    // The page decoded, the scaler's rows, 9 bytes for each new pixel, 6 for each of its blocks of 16 by 16, and 2 with a mask.
    [Theory]
    [InlineData(3, "269,019,600")]
    [InlineData(4, "316,684,800")]
    public void ScalingKeepsToTheLimit(int channels, string bytes)
    {
        const int Across = 4_600;
        const int Down = 4_200;
        (byte, int, int)[] components = [.. Enumerable.Range(1, channels).Select(id => ((byte)id, 1, 1))];
        var tile = new TestJpegEncoder(Across + 8, Down, components).Empty().Build();
        var image = TiffImage.Read(TestTiffJpegs.Page(Across, Down, Rgb, channels).Extra([.. Enumerable.Repeat(2, channels - 3)])
            .Tiles(Across + 8, Down).Segments(tile).Build());

        var streams = image.Downsampled(4_000, 3_510, 85, null, out var problem);

        Assert.Null(streams);
        Assert.Equal($"it would take {bytes} bytes to decode and scale, more than the 268,435,456 the library allows", problem);
    }

    [Fact]
    public void ItCopiesWhatItNeeds()
    {
        var jpeg = new TestJpegEncoder(Side, Side, (1, 1, 1)).Build();
        var file = TestTiffJpegs.Page(Width, Height, Black, 1).Tiles(Side, Side).Segments(TestTiffJpegs.WithoutTables(jpeg))
            .Bytes(TestTiffJpegs.JpegTables, TestTiffJpegs.Tables(jpeg)).Build();
        var image = TiffImage.Read(file);
        var expected = image.AsItIs(null).Colours.Data.ToArray();

        Array.Clear(file);

        Assert.Equal(expected, image.AsItIs(null).Colours.Data.ToArray());
    }

    private static int Smooth(int x, int y, int channel) => 60 + (2 * x) + y + (channel * (x - y) / 3);

    private void AssertNear(byte[] expected, byte[] actual, double mean)
    {
        Assert.Equal(expected.Length, actual.Length);
        var differences = expected.Zip(actual, (one, other) => Math.Abs(one - other)).ToList();
        output.WriteLine($"{differences.Max()} at most and {differences.Average():0.00} on average");
        Assert.InRange(differences.Average(), 0, mean);
    }
}
