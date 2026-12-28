using Maviray.Pdf.Elements;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Validation;
using Maviray.Pdf.Tests.Writer;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// The WebP reader (P4 image formats spec, WP-01 and WP-02), against Pillow and against the pixels the files were built from.
/// </summary>
public sealed class WebPImageTests
{
    // The size of the built images.
    private const int Width = 13;
    private const int Height = 7;

    private static readonly Dictionary<string, Func<byte[]>> Files = new()
    {
        ["texture-lossless.webp"] = () => TestImages.Bytes("texture-lossless.webp"),
        ["texture-lossless-alpha.webp"] = () => TestImages.Bytes("texture-lossless-alpha.webp"),
        ["texture-lossless-palette.webp"] = () => TestImages.Bytes("texture-lossless-palette.webp"),
        ["texture-lossless-frames.webp"] = () => TestImages.Bytes("texture-lossless-frames.webp"),
        ["extended"] = () => TestWebP.File(TestWebP.Extended(Width, Height, TestWebP.Alpha), Chunk(Pixels(opaque: false))),
        ["a frame on its canvas"] = () => OnACanvas(TestWebP.Alpha, Pixels(opaque: false)),
    };

    public static TheoryData<string> FileNames => [.. Files.Keys];

    [Theory]
    [MemberData(nameof(FileNames))]
    public void EachFileMatchesPillow(string name)
    {
        var file = Files[name]();
        var path = GeneratedFiles.SaveAs(file, $"-{name.Replace(' ', '-')}.webp");

        var image = WebPImage.Read(file);

        var expected = Pillow.ReadRgba(path);
        Assert.Equal((expected.Width, expected.Height), (image.PixelWidth, image.PixelHeight));
        Assert.Equal(expected.Samples, DecodedPixels.Rgba(image));
    }

    [Fact]
    public void ALossyImageIsRefused()
    {
        var file = TestWebP.File(TestWebP.Chunk("VP8 ", TestWebP.LossyHeader(Width, Height)));

        var error = Assert.Throws<NotSupportedException>(() => WebPImage.Read(file));

        Assert.Equal("The WebP holds lossy image data, which the library doesn't read.", error.Message);
    }

    // Around it is transparent, where Pillow draws black without the file's alpha flag.
    [Fact]
    public void TheFirstFrameIsPlacedOnItsCanvas()
    {
        var pixels = Pixels(opaque: true);

        var image = WebPImage.Read(OnACanvas(0, pixels));

        Assert.Equal((20, 15), (image.PixelWidth, image.PixelHeight));
        Assert.True(image.HasSoftMask);
        var actual = DecodedPixels.Rgba(image);
        for (var i = 0; i < 20 * 15; i++)
        {
            var (x, y) = ((i % 20) - 4, (i / 20) - 6);
            var expected = x is >= 0 and < Width && y is >= 0 and < Height ? pixels[(y * Width) + x] : 0;
            Assert.Equal(expected, Argb(actual.AsSpan(4 * i, 4)));
        }
    }

    [Fact]
    public void OnlyTransparencyInUseMakesAMask()
    {
        var pixels = Pixels(opaque: true);

        var unused = WebPImage.Read(File(pixels, alphaBit: true));
        var none = WebPImage.Read(File(pixels, alphaBit: false));
        pixels[^1] = 0xFE102030;
        var used = WebPImage.Read(File(pixels, alphaBit: false));

        Assert.All([unused, none], image =>
        {
            Assert.False(image.HasSoftMask);
            Assert.Null(image.Decode().Mask);
        });
        Assert.True(used.HasSoftMask);
        Assert.Equal([.. Enumerable.Repeat((byte)255, pixels.Length - 1), 254], used.Decode().Mask!);
        Assert.Equal([0x10, 0x20, 0x30], used.Decode().Colour[^3..]);
    }

    [Fact]
    public void ItHasTheSizeAndTurnOfItsExif()
    {
        var exif = TestJpegBuilder.ExifPayload(6, (300, 1), (150, 1), 2);
        var chunk = Chunk(Pixels(opaque: true));

        var plain = WebPImage.Read(TestWebP.File(chunk));
        var turned = WebPImage.Read(TestWebP.File(TestWebP.Extended(Width, Height), chunk, TestWebP.Chunk("EXIF", exif[6..])));

        Assert.Equal(("WebP", Width, Height, 1, 96d, 96d), About(plain));
        Assert.Equal(("WebP", Width, Height, 6, 300d, 150d), About(turned));
        Assert.False(plain.IsCmyk);

        static (string, int, int, int, double, double) About(WebPImage image) =>
            (image.Format, image.PixelWidth, image.PixelHeight, image.Orientation, image.HorizontalResolution, image.VerticalResolution);
    }

    // At its own size it is drawn as a JPEG of as many pixels with the same Exif is: turned, and as large.
    [Fact]
    public void ExifTurnsAndSizesIt()
    {
        var exif = TestJpegBuilder.ExifPayload(6, (300, 1), (300, 1), 2);
        var jpeg = new TestJpegBuilder().Tables().Segment(0xE1, exif).Frame(48, 32).Scan(1, 2, 3).End().Build();
        var webP = TestWebP.File(
            TestWebP.Extended(48, 32), TestWebP.Chunk("VP8L", TestVp8lWriter.OneColour(48, 32, 0xFF336699)), TestWebP.Chunk("EXIF", exif));

        var size = OwnSize(webP);

        Assert.Equal(OwnSize(jpeg), size);
        Assert.Equal((32 * 72 / 300d, 48 * 72 / 300d), (size.Width, size.Height));

        static Size OwnSize(byte[] file) => new ImageElement(RasterImage.Read(file), ImageFit.Width)
            .Measure(new Size(double.PositiveInfinity, 742), new PageContext(1, 1, isRenderPass: false))
            .Size;
    }

    [Fact]
    public void TheLimitIsWorkedOutFromTheHeader()
    {
        const string TooLarge = "The WebP takes {0} bytes decoded, more than the 268,435,456 the library decodes.";
        var data = Pixels(opaque: true);
        byte[] Early(int height, bool alpha = false) =>
            TestWebP.File(TestWebP.Chunk("VP8L", [.. TestWebP.Header(16_384, height, alpha), .. new TestVp8lWriter(Width, Height, data).Build()[5..]]));
        var halfClear = TestWebP.File(TestWebP.Chunk("VP8L", TestVp8lWriter.OneColour(16_384, 5_461, 0x80336699)));

        Assert.Equal(
            "The WebP is damaged: its image data ends before its last pixel.",
            Assert.Throws<InvalidDataException>(() => WebPImage.Read(Early(5_461))).Message);
        Assert.Equal(TooLarge.Replace("{0}", "268,468,224"), Refusal(Early(5_462)));
        Assert.Equal(TooLarge.Replace("{0}", "357,892,096"), Refusal(Early(5_461, alpha: true)));
        Assert.Equal(TooLarge.Replace("{0}", "357,892,096"), Refusal(halfClear));

        // A frame that doesn't cover its canvas needs a mask.
        var frame = TestWebP.Frame(0, 0, Width, Height, Chunk(data));
        Assert.Equal(TooLarge.Replace("{0}", "357,892,096"), Refusal(TestWebP.File(TestWebP.Extended(16_384, 5_461, TestWebP.Animation), frame)));

        static string Refusal(byte[] file) => Assert.Throws<NotSupportedException>(() => WebPImage.Read(file)).Message;
    }

    // What a copy can reach takes 4 MiB, and only once the codes are read.
    [Fact]
    public void AHugeHeaderAllocatesLittle()
    {
        var data = new TestVp8lWriter(Width, Height, Pixels(opaque: true)).Build()[5..];
        byte[] Early(int height, bool alpha) => TestWebP.File(TestWebP.Chunk("VP8L", [.. TestWebP.Header(16_384, height, alpha), .. data]));
        var (within, over, withAlpha) = (Early(5_461, false), Early(5_462, false), Early(5_461, true));

        Assert.InRange(Allocated<InvalidDataException>(within), 0, 5 << 20);
        Assert.InRange(Allocated<NotSupportedException>(over), 0, 1 << 20);
        Assert.InRange(Allocated<NotSupportedException>(withAlpha), 0, 1 << 20);

        static long Allocated<TException>(byte[] file)
            where TException : Exception
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            Assert.Throws<TException>(() => WebPImage.Read(file));
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }
    }

    [Fact]
    public void ItIsWrittenAsRgb()
    {
        const string Entries = "/Type /XObject /Subtype /Image /Width 13 /Height 7 /ColorSpace";
        var (opaque, clear) = (Pixels(opaque: true), Pixels(opaque: false));

        var plain = WebPImage.Read(File(opaque)).AsItIs(null);
        var masked = WebPImage.Read(File(clear)).AsItIs(null);
        var profiled = WebPImage.Read(TestWebP.File(
            TestWebP.Extended(Width, Height), TestWebP.Chunk("ICCP", TestProfiles.DisplayP3V2), Chunk(opaque)));

        Assert.Equal($"<<{Entries} /DeviceRGB /BitsPerComponent 8>>", Serialized.Of(plain.Colours.Dictionary));
        Assert.Equal(Rgb(opaque), plain.Colours.Data.ToArray());
        Assert.Null(plain.Mask);
        Assert.Equal($"<<{Entries} /DeviceRGB /BitsPerComponent 8>>", Serialized.Of(masked.Colours.Dictionary));
        Assert.Equal(Rgb(clear), masked.Colours.Data.ToArray());
        Assert.Equal($"<<{Entries} /DeviceGray /BitsPerComponent 8>>", Serialized.Of(masked.Mask!.Dictionary));
        Assert.Equal(clear.Select(pixel => (byte)(pixel >> 24)), masked.Mask.Data.ToArray());
        Assert.Equal(TestProfiles.DisplayP3V2, profiled.Profile!.Bytes.ToArray());
        Assert.Equal(
            $"<<{Entries} [/ICCBased 5 0 R] /BitsPerComponent 8>>",
            Serialized.Of(profiled.AsItIs(new PdfReference(5)).Colours.Dictionary));
    }

    [Fact]
    public void ItGivesTheReasonForAnIgnoredProfile()
    {
        var image = WebPImage.Read(TestWebP.File(
            TestWebP.Extended(Width, Height), Chunk(Pixels(opaque: true)), TestWebP.Chunk("ICCP", TestProfiles.DisplayP3V2)));

        Assert.Null(image.Profile);
        Assert.Equal("its ICCP chunk comes after its image", image.IgnoredProfileReason);
    }

    // A logo's edges don't darken from the colours under its transparent pixels.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItScalesAsAPngDoes(bool transparent)
    {
        var pixels = Noise(24 * 18, opaque: true);
        for (var i = 0; transparent && i < pixels.Length; i++)
        {
            // A disc, half transparent at its edge, and bright red under what is transparent.
            var distance = Math.Pow((i % 24) - 11.5, 2) + Math.Pow((i / 24) - 8.5, 2);
            pixels[i] = distance < 30 ? pixels[i] : distance < 50 ? (pixels[i] & 0xFFFFFF) | 0x80000000 : 0x00FF0000;
        }

        ushort[] samples = [.. pixels.SelectMany(pixel => transparent
            ? new ushort[] { (byte)(pixel >> 16), (byte)(pixel >> 8), (byte)pixel, (byte)(pixel >> 24) }
            : [(byte)(pixel >> 16), (byte)(pixel >> 8), (byte)pixel])];
        var png = new TestPngBuilder(24, 18, transparent ? 6 : 2, 8).Pixels(samples).Build();

        var expected = PngImage.Read(png).Downsampled(12, 9, 85, null, out _)!;
        var scaled = WebPImage.Read(TestWebP.File(TestWebP.Chunk("VP8L", new TestVp8lWriter(24, 18, pixels).Build())))
            .Downsampled(12, 9, 85, null, out var problem)!;

        Assert.Null(problem);
        Assert.Equal(Serialized.Of(expected.Colours.Dictionary), Serialized.Of(scaled.Colours.Dictionary));
        Assert.Equal(expected.Colours.Data.ToArray(), scaled.Colours.Data.ToArray());
        Assert.Equal(transparent, scaled.Mask is not null);
        Assert.Equal(expected.Mask?.Data.ToArray(), scaled.Mask?.Data.ToArray());
    }

    [Fact]
    public void ItCopiesWhatItNeeds()
    {
        var file = TestImages.Bytes("texture-lossless-alpha.webp");
        var image = WebPImage.Read(file);
        var expected = image.Decode();

        Array.Clear(file);

        var (colour, mask) = image.Decode();
        Assert.Equal(expected.Colour, colour);
        Assert.Equal(expected.Mask, mask);
    }

    [Fact]
    public void OneFileHasOneDigest()
    {
        var (first, second) = (File(Pixels(opaque: true)), File(Pixels(opaque: false)));

        Assert.Equal(WebPImage.Read(first).Digest, WebPImage.Read((byte[])first.Clone()).Digest);
        Assert.NotEqual(WebPImage.Read(first).Digest, WebPImage.Read(second).Digest);
    }

    [Fact]
    public void ItRefusesNull() => Assert.Throws<ArgumentNullException>(() => WebPImage.Read(null!));

    private static byte[] File(uint[] pixels, bool? alphaBit = null)
    {
        var writer = new TestVp8lWriter(Width, Height, pixels);
        return TestWebP.File(TestWebP.Chunk("VP8L", (alphaBit is { } alpha ? writer.AlphaBit(alpha) : writer).Build()));
    }

    private static byte[] Chunk(uint[] pixels) => TestWebP.Chunk("VP8L", new TestVp8lWriter(Width, Height, pixels).Build());

    // An animation whose first frame is the image, at (4, 6) on a canvas of 20 by 15.
    private static byte[] OnACanvas(byte flags, uint[] pixels) => TestWebP.File(
        TestWebP.Extended(20, 15, (byte)(TestWebP.Animation | flags)),
        TestWebP.Chunk("ANIM", 10, 20, 30, 255, 0, 0),
        TestWebP.Frame(4, 6, Width, Height, Chunk(pixels)),
        TestWebP.Frame(0, 0, Width, Height, Chunk(Noise(Width * Height, opaque: true))));

    private static uint[] Pixels(bool opaque) => Noise(Width * Height, opaque);

    private static uint[] Noise(int count, bool opaque)
    {
        var random = new Random(252);
        return [.. Enumerable.Range(0, count).Select(_ => (uint)random.NextInt64(1L << 32) | (opaque ? 0xFF000000 : 0))];
    }

    private static byte[] Rgb(uint[] pixels) =>
        [.. pixels.SelectMany(pixel => new[] { (byte)(pixel >> 16), (byte)(pixel >> 8), (byte)pixel })];

    private static uint Argb(ReadOnlySpan<byte> rgba) => ((uint)rgba[3] << 24) | ((uint)rgba[0] << 16) | ((uint)rgba[1] << 8) | rgba[2];
}
