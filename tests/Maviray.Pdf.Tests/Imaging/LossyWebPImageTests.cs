using Maviray.Pdf.Elements;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Validation;
using Maviray.Pdf.Tests.Writer;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// A lossy WebP as an image (P4 image formats spec, WP-03): its colours and its mask against Pillow's, and the JPEG that it is
/// written as.
/// </summary>
public sealed class LossyWebPImageTests(ITestOutputHelper output)
{
    // A frame, smaller than its canvas of 21 by 15, at (4, 6).
    private const int Width = 13;
    private const int Height = 7;

    private static readonly Dictionary<string, Func<byte[]>> Files = new()
    {
        ["texture-lossy.webp"] = () => TestImages.Bytes("texture-lossy.webp"),
        ["texture-lossy-alpha.webp"] = () => TestImages.Bytes("texture-lossy-alpha.webp"),
        ["landscape-lossy.webp"] = () => TestImages.Bytes("landscape-lossy.webp"),
        ["1 by 1"] = () => File(Smooth(1, 1)),
        ["1 by 40"] = () => File(Smooth(1, 40)),
        ["33 by 17"] = () => File(Smooth(33, 17)),
        ["33 by 17, raw alpha"] = () => File(Smooth(33, 17), TestWebPAlpha.Data(Ramp(33, 17), 33)),
        ["33 by 17, compressed alpha"] = () => File(Smooth(33, 17), TestWebPAlpha.Data(Ramp(33, 17), 33, 3, compressed: true)),
    };

    public static TheoryData<string> FileNames => [.. Files.Keys];

    [Theory]
    [MemberData(nameof(FileNames))]
    public void EachFileMatchesPillow(string name)
    {
        var file = Files[name]();
        var expected = Pillow.ReadRgba(GeneratedFiles.SaveAs(file, $"-{Safe(name)}.webp"));

        var image = WebPImage.Read(file);

        Assert.Equal((expected.Width, expected.Height), (image.PixelWidth, image.PixelHeight));
        var actual = DecodedPixels.Rgba(image);
        Assert.Equal(expected.Samples.Where((_, i) => i % 4 == 3), actual.Where((_, i) => i % 4 == 3));
        var colours = Colours(DecodedPixels.WithHiddenColours(expected.Samples, expected.Width, 3));
        AssertNear(colours, Colours(actual), 2, 0.5);
        AssertNear(colours, ReadJpeg(image.AsItIs(null), Safe(name)), 32, 4);
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(15, 0, 0)]
    [InlineData(16, 0, 1)]
    [InlineData(17, 1, 2)]
    [InlineData(64, 56, 55)]
    [InlineData(127, 129, 127)]
    [InlineData(128, 130, 128)]
    [InlineData(129, 132, 129)]
    [InlineData(235, 255, 250)]
    [InlineData(240, 255, 255)]
    [InlineData(255, 255, 255)]
    public void TheRangeIsWidened(byte sample, byte luma, byte chroma)
    {
        Assert.Equal(luma, VideoColours.Luma(sample));
        Assert.Equal(chroma, VideoColours.Chroma(sample));
    }

    // Black, white and the primaries, as Rec. 601's equations give them in fractions, and both ends of the range.
    [Theory]
    [InlineData(16, 128, 128, 0, 0, 0)]
    [InlineData(235, 128, 128, 255, 255, 255)]
    [InlineData(81, 90, 240, 254, 0, 0)]
    [InlineData(145, 54, 34, 0, 255, 1)]
    [InlineData(41, 240, 110, 0, 0, 255)]
    [InlineData(210, 16, 146, 255, 255, 0)]
    [InlineData(170, 166, 16, 1, 255, 255)]
    [InlineData(106, 202, 222, 255, 0, 254)]
    [InlineData(0, 0, 0, 0, 136, 0)]
    [InlineData(255, 255, 255, 255, 125, 255)]
    public void TheColoursAreRec601s(int luma, int blue, int red, byte expectedRed, byte expectedGreen, byte expectedBlue) =>
        Assert.Equal((expectedRed, expectedGreen, expectedBlue), VideoColours.Rgb(luma, 16 * blue, 16 * red));

    [Fact]
    public void ItIsWrittenAsAJpeg()
    {
        const string Entries = "/Type /XObject /Subtype /Image /Width 13 /Height 7 /ColorSpace";
        var vp8 = Smooth(Width, Height);
        byte[] opaque = [.. Enumerable.Repeat((byte)255, Width * Height)];
        byte[] nearly = [.. opaque[1..], 254];

        var plain = WebPImage.Read(File(vp8));
        var unused = WebPImage.Read(File(vp8, TestWebPAlpha.Data(opaque, Width, 1, compressed: true)));
        var masked = WebPImage.Read(File(vp8, TestWebPAlpha.Data(nearly, Width)));
        var profiled = WebPImage.Read(TestWebP.File(
            TestWebP.Extended(Width, Height), TestWebP.Chunk("ICCP", TestProfiles.DisplayP3V2), TestWebP.Chunk("VP8 ", vp8.Build())));

        var streams = plain.AsItIs(null);
        Assert.Equal($"<<{Entries} /DeviceRGB /BitsPerComponent 8>>", Serialized.Of(streams.Colours.Dictionary));
        Assert.Equal("DCTDecode", streams.Colours.EncodedWith?.Value);
        var segments = JpegEncoderTests.Segments(streams.Colours.Data.ToArray()).ToDictionary(segment => segment.Marker, segment => segment.Payload);
        Assert.Equal([8, 0, Height, 0, Width, 3, 1, 0x22, 0, 2, 0x11, 1, 3, 0x11, 1], segments[0xC0]);
        Assert.Equal([0, .. Bytes(JpegQuantizers.Luminance(90)), 1, .. Bytes(JpegQuantizers.Chrominance(90))], segments[0xDB]);
        Assert.All([plain, unused], image =>
        {
            Assert.False(image.HasSoftMask);
            Assert.Null(image.AsItIs(null).Mask);
        });
        Assert.Equal(streams.Colours.Data.ToArray(), unused.AsItIs(null).Colours.Data.ToArray());

        var (colours, mask) = masked.AsItIs(null);
        Assert.True(masked.HasSoftMask);
        Assert.Equal(streams.Colours.Data.ToArray(), colours.Data.ToArray());
        Assert.Equal($"<<{Entries} /DeviceGray /BitsPerComponent 8>>", Serialized.Of(mask!.Dictionary));
        Assert.Null(mask.EncodedWith);
        Assert.Equal(nearly, mask.Data.ToArray());

        Assert.Equal(TestProfiles.DisplayP3V2, profiled.Profile!.Bytes.ToArray());
        Assert.Equal(
            $"<<{Entries} [/ICCBased 5 0 R] /BitsPerComponent 8>>",
            Serialized.Of(profiled.AsItIs(new PdfReference(5)).Colours.Dictionary));

        static IEnumerable<byte> Bytes(IEnumerable<ushort> entries) => entries.Select(entry => (byte)entry);
    }

    // Around it is transparent, and as its edge is, which the JPEG would otherwise smear.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheFirstFrameIsPlacedOnItsCanvas(bool hasAlpha)
    {
        var vp8 = Slopes(Width, Height);
        var alphas = hasAlpha ? Ramp(Width, Height) : [.. Enumerable.Repeat((byte)255, Width * Height)];
        var alone = WebPImage.Read(File(vp8));

        var image = WebPImage.Read(OnACanvas(21, 15, vp8, hasAlpha ? TestWebPAlpha.Data(alphas, Width, 2) : null));

        Assert.Equal((21, 15), (image.PixelWidth, image.PixelHeight));
        var expected = Colours(DecodedPixels.Rgba(alone));
        var actual = DecodedPixels.Rgba(image);
        for (var i = 0; i < 21 * 15; i++)
        {
            var (x, y) = ((i % 21) - 4, (i / 21) - 6);
            var inside = x is >= 0 and < Width && y is >= 0 and < Height;
            var nearest = (Math.Clamp(y, 0, Height - 1) * Width) + Math.Clamp(x, 0, Width - 1);
            Assert.Equal([.. expected.AsSpan(3 * nearest, 3), inside ? alphas[nearest] : (byte)0], actual[(4 * i)..(4 * (i + 1))]);
        }

        Assert.Equal(actual.Where((_, i) => i % 4 == 3), image.AsItIs(null).Mask!.Data.ToArray());
        var (own, placed) = (ReadJpeg(alone.AsItIs(null), "alone"), ReadJpeg(image.AsItIs(null), "placed"));
        var cut = Enumerable.Range(0, Height).SelectMany(y => placed.AsSpan(3 * (((y + 6) * 21) + 4), 3 * Width).ToArray()).ToArray();
        var (ownWorst, _) = Difference(expected, own);
        var (worst, _) = Difference(expected, cut);
        output.WriteLine($"{worst} at most on the canvas, {ownWorst} alone, of samples from {expected.Min()} to {expected.Max()}");
        Assert.InRange(expected.Max() - expected.Min(), 100, 255);
        Assert.InRange(worst, 0, ownWorst + 2);
    }

    // A square of one light macroblock, and pure blue under alpha 0 around it.
    [Fact]
    public void TransparentEdgesStayClean()
    {
        const int Side = 80;
        var vp8 = Flat(Side, Side, index => index == 12 ? (200, 128, 128) : (41, 240, 110));
        byte[] alphas = [.. Enumerable.Range(0, Side * Side).Select(i => (byte)(InSquare(i % Side, Side) && InSquare(i / Side, Side) ? 255 : 0))];
        var image = WebPImage.Read(File(vp8, TestWebPAlpha.Data(alphas, Side)));
        var light = Colours(DecodedPixels.Rgba(image))[3 * ((40 * Side) + 40)];
        Assert.InRange(light, 200, 230);

        AssertClean(image.AsItIs(null), Side, "full");
        AssertClean(image.Downsampled(Side / 2, Side / 2, 85, null, out _)!, Side / 2, "half");

        static bool InSquare(int place, int side) => place / (side / 5) == 2;

        void AssertClean(ImageStreams streams, int side, string name)
        {
            var colours = ReadJpeg(streams, name);
            var mask = streams.Mask!.Data.ToArray();
            var darkest = Enumerable.Range(0, colours.Length)
                .Min(i => ((colours[i] * mask[i / 3]) + (255 * (255 - mask[i / 3])) + 127) / 255);
            output.WriteLine($"{name}: the darkest sample over white is {darkest}, and the square's is {light}");
            Assert.Equal(side * side / 25, mask.Count(alpha => alpha == 255));
            Assert.InRange(darkest, light - 32, 255);
        }
    }

    // The size on the page is seldom one where an edge lies between two blocks of the JPEG. The hidden colour is far from the
    // visible one, and starts a macroblock away from it, so that the WebP itself has none of it at the edge. The same picture
    // scaled without loss shows how it should look over white and over black.
    [Theory]
    [InlineData("a light square on blue")]
    [InlineData("a yellow disc on black")]
    public void TransparentEdgesStayCleanAtEverySize(string name)
    {
        var image = Logo(name);
        var worst = new List<int>();
        for (var side = 150; side >= 20; side -= 13)
        {
            var (jpeg, exact) = (image.Downsampled(side, side, 85, null, out _)!, image.WithExactPixels.Downsampled(side, side, 85, null, out _)!);
            var (colours, expected, mask) = (ReadJpeg(jpeg, $"{Safe(name)}-{side}"), exact.Colours.Data.ToArray(), exact.Mask!.Data.ToArray());
            Assert.Equal(mask, jpeg.Mask!.Data.ToArray());

            // Over white and over black, the backdrop's part is the same in both.
            worst.Add(Enumerable.Range(0, colours.Length).Max(i => Math.Abs(colours[i] - expected[i]) * mask[i / 3] / 255));
        }

        output.WriteLine($"{name}: {string.Join(", ", worst)}");
        Assert.All(worst, difference => Assert.InRange(difference, 0, 2));
    }

    // At its own size it is the viewer that scales it, the colours apart from the mask. So no pixel may keep the hidden colour,
    // with exact pixels or without (IF-03).
    [Theory]
    [InlineData("a light square on blue")]
    [InlineData("a yellow disc on black")]
    public void HiddenPixelsTakeTheNearestColour(string name)
    {
        var image = Logo(name);
        var decoded = DecodedPixels.Rgba(image);

        Assert.Single(decoded.Chunk(4).Select(pixel => (pixel[0], pixel[1], pixel[2])).Distinct());
        Assert.Equal(Colours(decoded), image.WithExactPixels.AsItIs(null).Colours.Data.ToArray());
        AssertNear(Colours(decoded), ReadJpeg(image.AsItIs(null), Safe(name)), 2, 1);
    }

    // Two by two pixels share their chroma, so it is seen when any of the four is: here one in each four, in red beside blue.
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    public void ChromaIsKeptWhereAnyOfItsPixelsIsSeen(int column, int row)
    {
        var vp8 = Flat(32, 16, index => index == 0 ? (81, 90, 240) : (41, 240, 110));
        byte[] alphas = [.. Enumerable.Range(0, 32 * 16)
            .Select(i => (byte)(i % 32 >= 16 || (i % 2 == column && i / 32 % 2 == row) ? 255 : 0))];
        var image = WebPImage.Read(File(vp8, TestWebPAlpha.Data(alphas, 32)));

        var written = ReadJpeg(image.AsItIs(null), $"red-and-blue-{column}-{row}").Chunk(3).ToArray();

        // The middles of both, away from where a reader interpolates between them.
        Assert.All(Enumerable.Range(0, 16 * 12), i => Assert.InRange(written[(i / 12 * 32) + (i % 12)][0], 245, 255));
        Assert.All(Enumerable.Range(0, 16 * 12), i => Assert.InRange(written[(i / 12 * 32) + 20 + (i % 12)][0], 0, 10));
    }

    // One pixel is hidden, whose colours are its neighbours', so nothing may change: every row is where it was.
    [Theory]
    [InlineData(80, 80)]
    [InlineData(33, 49)]
    public void ThePlanesAreThePictures(int width, int height)
    {
        var vp8 = Flat(width, height, index => (60 + (5 * index), 100 + (3 * index), 160 - (2 * index)));
        byte[] alphas = [.. Enumerable.Range(0, width * height).Select(i => (byte)(i == (5 * width) + 5 ? 0 : 255))];

        var opaque = WebPImage.Read(File(vp8)).AsItIs(null);
        var streams = WebPImage.Read(File(vp8, TestWebPAlpha.Data(alphas, width))).AsItIs(null);

        Assert.Equal(alphas, streams.Mask!.Data.ToArray());
        Assert.Equal(opaque.Colours.Data.ToArray(), streams.Colours.Data.ToArray());
    }

    [Fact]
    public void ItIsScaledToAJpeg()
    {
        var landscape = TestImages.Bytes("landscape-lossy.webp");
        var expected = Pillow.Reduce(GeneratedFiles.SaveAs(landscape, "-landscape.webp"), 2, 2);
        var clear = TestImages.Bytes("texture-lossy-alpha.webp");
        var expectedMask = Pillow.AreaAverage(GeneratedFiles.SaveAs(clear, "-clear.webp"), 30, 23);

        var streams = WebPImage.Read(landscape).Downsampled(240, 180, 85, null, out var problem)!;
        var masked = WebPImage.Read(clear).Downsampled(30, 23, 40, new PdfReference(5), out _)!;

        Assert.Null(problem);
        Assert.Null(streams.Mask);
        Assert.Equal(
            "<</Type /XObject /Subtype /Image /Width 240 /Height 180 /ColorSpace /DeviceRGB /BitsPerComponent 8>>",
            Serialized.Of(streams.Colours.Dictionary));
        AssertSegments(streams, 240, 180, 85);
        AssertNear(expected.Samples, ReadJpeg(streams, "landscape"), 255, 4);

        Assert.Equal(
            "<</Type /XObject /Subtype /Image /Width 30 /Height 23 /ColorSpace [/ICCBased 5 0 R] /BitsPerComponent 8>>",
            Serialized.Of(masked.Colours.Dictionary));
        AssertSegments(masked, 30, 23, 40);
        Assert.Equal(
            "<</Type /XObject /Subtype /Image /Width 30 /Height 23 /ColorSpace /DeviceGray /BitsPerComponent 8>>",
            Serialized.Of(masked.Mask!.Dictionary));
        AssertNear([.. expectedMask.Samples.Where((_, i) => i % 4 == 3)], masked.Mask.Data.ToArray(), 1, 1);

        static void AssertSegments(ImageStreams streams, int width, int height, int quality)
        {
            Assert.Equal("DCTDecode", streams.Colours.EncodedWith?.Value);
            var segments = JpegEncoderTests.Segments(streams.Colours.Data.ToArray()).ToDictionary(segment => segment.Marker, segment => segment.Payload);
            Assert.Equal([8, 0, (byte)height, 0, (byte)width, 3, 1, 0x22, 0, 2, 0x11, 1, 3, 0x11, 1], segments[0xC0]);
            Assert.Equal(JpegQuantizers.Luminance(quality).Select(entry => (byte)entry), segments[0xDB].Skip(1).Take(64));
        }
    }

    // Only a canvas can be so large, and no JPEG can.
    [Fact]
    public void ASideOver65535IsWrittenWithoutLoss()
    {
        var vp8 = Smooth(Width, Height);
        var (most, over) = (WebPImage.Read(OnACanvas(65_535, 16, vp8)), WebPImage.Read(OnACanvas(65_536, 16, vp8)));

        Assert.Equal("DCTDecode", most.AsItIs(null).Colours.EncodedWith?.Value);
        AssertLossless(over.AsItIs(null), 65_536, 16);
        AssertLossless(over.Downsampled(65_536, 8, 85, null, out _)!, 65_536, 8);
        Assert.Equal("DCTDecode", over.Downsampled(65_535, 8, 85, null, out _)!.Colours.EncodedWith?.Value);

        static void AssertLossless(ImageStreams streams, int width, int height)
        {
            Assert.Null(streams.Colours.EncodedWith);
            Assert.Equal(3 * width * height, streams.Colours.Data.Length);
            Assert.Equal(width * height, streams.Mask!.Data.Length);
            Assert.Equal(
                $"<</Type /XObject /Subtype /Image /Width {width} /Height {height} /ColorSpace /DeviceRGB /BitsPerComponent 8>>",
                Serialized.Of(streams.Colours.Dictionary));
        }
    }

    [Fact]
    public void ExifTurnsAndSizesIt()
    {
        var file = TestWebP.File(
            TestWebP.Extended(48, 32),
            TestWebP.Chunk("ICCP", TestProfiles.DisplayP3V2),
            TestWebP.Chunk("VP8 ", Smooth(48, 32).Build()),
            TestWebP.Chunk("EXIF", TestJpegBuilder.ExifPayload(6, (300, 1), (300, 1), 2)));

        var image = WebPImage.Read(file);

        Assert.Equal(("WebP", 48, 32, 6, 300d, 300d), (image.Format, image.PixelWidth, image.PixelHeight, image.Orientation, image.HorizontalResolution, image.VerticalResolution));
        Assert.Equal(TestProfiles.DisplayP3V2, image.Profile!.Bytes.ToArray());
        var size = new ImageElement(image, ImageFit.Width)
            .Measure(new Size(double.PositiveInfinity, 742), new PageContext(1, 1, isRenderPass: false))
            .Size;
        Assert.Equal((32 * 72 / 300d, 48 * 72 / 300d), (size.Width, size.Height));
    }

    [Fact]
    public void TheLimitIsWorkedOutFromTheHeader()
    {
        const string TooLarge = "The WebP takes {0} bytes decoded, more than the 268,435,456 the library decodes.";
        var data = Smooth(64, 64).Build();
        byte[] Early(int height) => [.. TestWebP.LossyHeader(16_383, height, firstPartition: data.Length / 4), .. data[10..]];
        byte[] alpha = [0, 1, 2, 3];
        var frame = TestWebP.Frame(0, 0, Width, Height, TestWebP.Chunk("VP8 ", data));

        Assert.Equal(
            "The WebP is damaged: its image data ends before its last pixel.",
            Assert.Throws<InvalidDataException>(() => WebPImage.Read(File(Early(5_461)))).Message);
        Assert.Equal(TooLarge.Replace("{0}", "268,451,838"), Refusal(File(Early(5_462))));
        Assert.Equal(TooLarge.Replace("{0}", "357,870,252"), Refusal(File(Early(5_461), alpha, 16_383, 5_461)));
        Assert.Equal(TooLarge.Replace("{0}", "357,870,252"), Refusal(TestWebP.File(TestWebP.Extended(16_383, 5_461, TestWebP.Animation), frame)));

        static string Refusal(byte[] file)
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            var error = Assert.Throws<NotSupportedException>(() => WebPImage.Read(file));
            Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 1 << 20);
            return error.Message;
        }
    }

    // The scaler's rows, 9 bytes for each new pixel, 6 for each of its blocks of 16 by 16, and 2 with a mask. The image isn't
    // decoded for it.
    [Theory]
    [InlineData(false, "270,531,600")]
    [InlineData(true, "306,828,800")]
    public void ScalingKeepsToTheLimit(bool hasMask, string bytes)
    {
        var vp8 = new TestVp8Writer(4_600, 4_200) { IsSkipped = _ => true };
        var image = WebPImage.Read(hasMask ? File(vp8, TestWebPAlpha.Data(new byte[4_600 * 4_200], 4_600)) : File(vp8));

        var before = GC.GetAllocatedBytesForCurrentThread();
        var streams = image.Downsampled(4_500, 4_000, 85, null, out var problem);

        Assert.Null(streams);
        Assert.Equal($"it would take {bytes} bytes to decode and scale, more than the 268,435,456 the library allows", problem);
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 1 << 20);
    }

    [Fact]
    public void ItCopiesWhatItNeeds()
    {
        var file = TestImages.Bytes("texture-lossy-alpha.webp");
        var image = WebPImage.Read(file);
        var expected = image.AsItIs(null);

        Array.Clear(file);

        var actual = image.AsItIs(null);
        Assert.Equal(expected.Colours.Data.ToArray(), actual.Colours.Data.ToArray());
        Assert.Equal(expected.Mask!.Data.ToArray(), actual.Mask!.Data.ToArray());
    }

    // Small steps between its blocks, and colours near grey, so that a JPEG keeps it.
    private static TestVp8Writer Smooth(int width, int height) => Vp8Kinds.Mixed(width, height, most: 2) with { Quantizer = 10, FilterLevel = 30 };

    // Luma and chroma that change from side to side and from the top down, in every block of them.
    private static TestVp8Writer Slopes(int width, int height) => new(width, height)
    {
        Quantizer = 20,
        FilterLevel = 0,
        Coefficients = (_, block) => block switch
        {
            24 => [0, -24, -24],
            < 16 => [0, -4, -3],
            < 20 => [0, 5, -3],
            _ => [0, -4, 4],
        },
    };

    // 160 by 160 pixels, whose hidden colour is far from the visible one.
    private static WebPImage Logo(string name)
    {
        const int Side = 160;
        var isDisc = name.Contains("disc", StringComparison.Ordinal);
        var vp8 = Flat(Side, Side, index => (isDisc, index % 10 is > 0 and < 9 && index / 10 is > 0 and < 9) switch
        {
            (true, true) => (210, 16, 146),
            (true, false) => (16, 128, 128),
            (false, true) => (200, 128, 128),
            _ => (41, 240, 110),
        });
        byte[] alphas = [.. Enumerable.Range(0, Side * Side).Select(i => Alpha((i % Side) - 79.5, (i / Side) - 79.5))];
        return WebPImage.Read(File(vp8, TestWebPAlpha.Data(alphas, Side)));

        byte Alpha(double x, double y) => isDisc
            ? (byte)Math.Round(255 * Math.Clamp(48.5 - Math.Sqrt((x * x) + (y * y)), 0, 1))
            : (byte)(Math.Max(Math.Abs(x), Math.Abs(y)) < 48 ? 255 : 0);
    }

    // Each macroblock has one colour, given as its luma and chroma: what is added to the prediction from the left or from above.
    private static TestVp8Writer Flat(int width, int height, Func<int, (int Luma, int Blue, int Red)> colour)
    {
        // At quantizer 4 a chroma block's DC is worth 1 in each of its samples, and the second-order DC a quarter.
        var columns = (width + 15) / 16;
        return new TestVp8Writer(width, height)
        {
            Quantizer = 4,
            FilterLevel = 0,
            Luma = index => index % columns == 0 ? Vp8Mode.Vertical : Vp8Mode.Horizontal,
            Chroma = index => index % columns == 0 ? Vp8Mode.Vertical : Vp8Mode.Horizontal,
            Coefficients = (index, block) =>
            {
                var before = index == 0 ? (Luma: 127, Blue: 127, Red: 127) : colour(index % columns == 0 ? index - columns : index - 1);
                var (luma, blue, red) = colour(index);
                var step = block == 24 ? 4 * (luma - before.Luma) : block < 16 ? 0 : block < 20 ? blue - before.Blue : red - before.Red;
                return step == 0 ? [] : [step];
            },
        };
    }

    private static byte[] Ramp(int width, int height) =>
        [.. Enumerable.Range(0, width * height).Select(i => (byte)((7 * (i % width)) + (3 * (i / width)) + 5))];

    private static byte[] File(TestVp8Writer writer, byte[]? alpha = null) => File(writer.Build(), alpha, writer.Width, writer.Height);

    private static byte[] File(byte[] vp8, byte[]? alpha = null, int width = 0, int height = 0) => alpha is null
        ? TestWebP.File(TestWebP.Chunk("VP8 ", vp8))
        : TestWebP.File(TestWebP.Extended(width, height, TestWebP.Alpha), TestWebP.Chunk("ALPH", alpha), TestWebP.Chunk("VP8 ", vp8));

    // An animation whose first frame is at (4, 6).
    private static byte[] OnACanvas(int width, int height, TestVp8Writer writer, byte[]? alpha = null) => TestWebP.File(
        TestWebP.Extended(width, height, TestWebP.Animation),
        TestWebP.Chunk("ANIM", 10, 20, 30, 255, 0, 0),
        TestWebP.Frame(
            4, 6, writer.Width, writer.Height, [.. alpha is null ? Array.Empty<byte[]>() : [TestWebP.Chunk("ALPH", alpha)], TestWebP.Chunk("VP8 ", writer.Build())]));

    private static string Safe(string name) => name.Replace(' ', '-').Replace(",", "", StringComparison.Ordinal);

    private static byte[] Colours(byte[] rgba) => [.. rgba.Where((_, i) => i % 4 != 3)];

    private static byte[] ReadJpeg(ImageStreams streams, string name)
    {
        var read = Pillow.ReadRaw(GeneratedFiles.SaveAs(streams.Colours.Data.ToArray(), $"-{name}.jpg"));
        Assert.Equal("RGB", read.Mode);
        return read.Samples;
    }

    private void AssertNear(byte[] expected, byte[] actual, int most, double mean)
    {
        var (worst, average) = Difference(expected, actual);
        output.WriteLine($"{worst} at most and {average:0.00} on average, of {most} and {mean}");
        Assert.InRange(worst, 0, most);
        Assert.InRange(average, 0, mean);
    }

    private static (int Worst, double Average) Difference(byte[] expected, byte[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        var differences = expected.Zip(actual, (one, other) => Math.Abs(one - other)).ToList();
        return (differences.Max(), differences.Average());
    }
}
