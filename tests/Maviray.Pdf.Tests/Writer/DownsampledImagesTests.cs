using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using Maviray.Pdf.Drawing;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Text;
using Maviray.Pdf.Text;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Writer;

/// <summary>
/// The images of a document that scales them down (P4 image downsampling spec, DS-01 and DS-02): each is written once, when
/// the document closes, at the largest size that its draws need. The setting is 150 pixels per inch.
/// </summary>
public sealed class DownsampledImagesTests(ITestOutputHelper output)
{
    // As seen the box is an inch by two. Turned by a quarter, the image's stored width covers the two.
    [Theory]
    [InlineData(1, 150, 300)]
    [InlineData(2, 150, 300)]
    [InlineData(3, 150, 300)]
    [InlineData(4, 150, 300)]
    [InlineData(5, 300, 150)]
    [InlineData(6, 300, 150)]
    [InlineData(7, 300, 150)]
    [InlineData(8, 300, 150)]
    public void TheAxesFollowTheOrientation(int orientation, int width, int height)
    {
        byte[] exif = new TestJpegBuilder().Exif((ushort)orientation).Build()[2..];
        byte[] jpeg = JpegEncoder.Encode(Noise(800, 400, 1), 800, 400, 1, (1, 1), 85);
        var image = RasterImage.Read([.. jpeg[..2], .. exif, .. jpeg[2..]]);
        Assert.Equal(orientation, image.Orientation);

        Assert.Equal((width, height), Size(canvas => canvas.DrawImage(image, 10, 20, 72, 144)));
    }

    [Fact]
    public void ScaleCounts()
    {
        var image = Png(900, 900);
        var half = Transform.Scaling(0.5, 0.25);

        Assert.Equal((150, 75), Size(canvas => Through(canvas, half, () => canvas.DrawImage(image, 0, 0, 144, 144))));
        Assert.Equal((75, 19), Size(canvas => Through(canvas, half, () => Through(canvas, half, () => canvas.DrawImage(image, 0, 0, 144, 144)))));
    }

    // Of two inches by one and a quarter. A scale inside a turn shortens each side by its own factor. Around one, it shortens
    // each by both: 0.5 and 0.9 times the parts of the side that run across and down the page.
    [Fact]
    public void AScaleAroundATurnCountsForBothSides()
    {
        var image = Png(800, 500);
        var (scale, turn) = (Transform.Scaling(0.5, 0.9), Transform.Rotation(30));
        void Draw(PdfCanvas canvas) => canvas.DrawImage(image, 0, 0, 144, 90);

        Assert.Equal((150, 169), Size(canvas => Through(canvas, turn, () => Through(canvas, scale, () => Draw(canvas)))));
        Assert.Equal((188, 154), Size(canvas => Through(canvas, scale, () => Through(canvas, turn, () => Draw(canvas)))));
    }

    // At exactly 150 by 75 pixels. Turned and turned back, some draws are longer by a rounding in the last bit, which mustn't
    // ask for one pixel more. The largest size of them all is written.
    [Fact]
    public void TurningChangesNothing()
    {
        var image = Png(300, 150);
        void Draw(PdfCanvas canvas) => canvas.DrawImage(image, 0, 0, 72, 36);
        Assert.Equal((150, 75), Size(canvas =>
        {
            for (var tenth = 0; tenth <= 3_600; tenth++)
            {
                var (turn, back) = (Transform.Rotation(tenth / 10d), Transform.Rotation((3_600 - tenth) / 10d));
                Through(canvas, turn, () => Draw(canvas));
                Through(canvas, turn, () => Through(canvas, back, () => Draw(canvas)));
            }
        }));

        for (var degrees = 15; degrees < 360; degrees += 15)
        {
            Assert.Equal((150, 75), Size(canvas => Through(canvas, Transform.Rotation(degrees), () => Draw(canvas))));
        }

        foreach (var flip in new[] { Transform.Scaling(-1, 1), Transform.Scaling(1, -1), Transform.Translation(12.3, 4.56) })
        {
            Assert.Equal((150, 75), Size(canvas => Through(canvas, flip, () => canvas.DrawImage(image, 7.89, 0.12, 72, 36))));
        }
    }

    [Theory]
    [InlineData(18, 72)]
    [InlineData(72, 18)]
    public void OneFileIsWrittenOnceAtTheLargestSize(double first, double second)
    {
        var bytes = Document(To(150), canvas =>
        {
            Page(canvas, () => canvas.DrawImage(Png(600, 600), 0, 0, first, first));
            Page(canvas, () => canvas.DrawImage(Png(600, 600), 0, 0, second, second));
        });

        var image = Assert.Single(Images(bytes));
        Assert.Equal((150, 150), (image.Width, image.Height));
        Assert.Equal(2, Regex.Count(PdfFileStructure.Parse(bytes).Text, $"/XObject <</Im1 {image.Number} 0 R>>"));
    }

    [Fact]
    public void TheLargestIsTakenForEachAxis()
    {
        var image = Png(900, 900);

        Assert.Equal((300, 300), Size(canvas =>
        {
            canvas.DrawImage(image, 0, 0, 144, 36);
            canvas.DrawImage(image, 0, 100, 36, 144);
        }));
    }

    // P4.8 plan, ruling 3: each needs half of the image's pixels, along another axis.
    [Fact]
    public void DrawsThatNeedAllThePixelsTogether()
    {
        var image = Png(300, 300);
        void Draw(PdfCanvas canvas) => Page(canvas, () =>
        {
            canvas.DrawImage(image, 0, 0, 144, 72);
            canvas.DrawImage(image, 0, 200, 72, 144);
        });

        Assert.Equal(Image(Document(null, Draw)), Image(Document(To(150), Draw)));
    }

    [Fact]
    public void ADrawWithinTheThresholdKeepsTheFile()
    {
        var image = Png(300, 300);
        void Draw(PdfCanvas canvas) => Page(canvas, () =>
        {
            canvas.DrawImage(image, 0, 0, 10, 10);
            canvas.DrawImage(image, 0, 100, 120, 120);
        });

        Assert.Equal(Image(Document(null, Draw)), Image(Document(To(150), Draw)));
    }

    // Three images on two pages, the second drawn on both, between them a shadow, which is the image /Im2; and text.
    [Fact]
    public void ImagesAreWrittenAtCloseInFirstDrawOrder()
    {
        var images = new[] { Png(400, 200, seed: 1), Png(400, 200, seed: 2), Png(400, 200, seed: 3) };
        var text = PreparedParagraph.Prepare(new Paragraph([new TextSpan("Ab", new SpanStyle(LayoutTestFont.Font, 10))])).Fill(1000);
        var bytes = Document(To(150), canvas =>
        {
            Page(canvas, () =>
            {
                canvas.DrawImage(images[0], 0, 0, 72, 36);
                canvas.DrawShadow(new ShadowShape(0, 2, 100, 40, 0, 6), new RgbColor(0, 0, 0), 0.3);
                canvas.DrawImage(images[1], 0, 100, 72, 36);
                canvas.DrawTextLine(text, 0, 72, 200, [new(new RgbColor(0, 0, 0))]);
            });
            Page(canvas, () =>
            {
                canvas.DrawImage(images[2], 0, 0, 72, 36);
                canvas.DrawImage(images[1], 0, 100, 36, 18);
            });
        });

        var structure = PdfFileStructure.Parse(bytes);
        var pages = Regex.Matches(structure.Text, "/Type /Page /Parent [^\n]*").ToArray();
        int NumberOf(int page, string name) => int.Parse(Regex.Match(pages[page].Value, $"/{name} (\\d+) 0 R").Groups[1].Value, CultureInfo.InvariantCulture);
        long[] scaled = [structure.Offsets[NumberOf(0, "Im1")], structure.Offsets[NumberOf(0, "Im3")], structure.Offsets[NumberOf(1, "Im4")]];
        Assert.Equal(scaled.Order(), scaled);
        Assert.Equal(NumberOf(0, "Im3"), NumberOf(1, "Im3"));
        Assert.True(structure.Offsets[NumberOf(0, "Im2")] < pages[0].Index, "The shadow is written after its page.");
        Assert.True(pages[1].Index < scaled[0], "An image is written before the last page.");
        Assert.True(structure.Text.IndexOf("/Type /FontDescriptor", StringComparison.Ordinal) < scaled[0], "An image is written before the fonts.");
        Assert.All(Images(bytes).Where(image => image.Width == 150), image => Assert.Equal(75, image.Height));
        Assert.Equal(3, Images(bytes).Count(image => image.Width == 150));
    }

    // Each at 1.6 times the setting, where averages of two colours are many colours. The first is a palette's indices of 1
    // bit. The third has one colour, which takes next to nothing at either size, and an alpha of 0 or 255: its colours are
    // shorter scaled, and its mask is longer.
    [Fact]
    public void TheSmallerIsKept()
    {
        var palette = RasterImage.Read(new TestPngBuilder(64, 64, 3, 1).Palette((10, 90, 200), (250, 30, 60)).Pixels(Random(64 * 64, 2)).Build());
        ushort[] alphas = Random(160 * 160, 2);
        var transparent = RasterImage.Read(new TestPngBuilder(160, 160, 6, 8).Pixels([.. alphas.SelectMany(alpha => new ushort[] { 9, 8, 7, (ushort)(255 * alpha) })]).Build());

        Assert.True(IsKept(palette, 64 * 72 / 240d));
        Assert.False(IsKept(Png(64, 64), 64 * 72 / 240d));
        Assert.True(IsKept(transparent, 48));

        static bool IsKept(RasterImage image, double points)
        {
            void Draw(PdfCanvas canvas) => Page(canvas, () => canvas.DrawImage(image, 0, 0, points, points));
            var written = Images(Document(To(150), Draw));
            var asItIs = Images(Document(null, Draw));
            Assert.Equal(asItIs.Count, written.Count);
            return asItIs.Select(one => one.Text).Order(StringComparer.Ordinal).SequenceEqual(written.Select(one => one.Text).Order(StringComparer.Ordinal));
        }
    }

    // #234's review: a PNG that PDF can't read as it is is decoded once more, to compare. Of its compressed streams no more is
    // held than the scaled image takes, or a document could fail that is written without the setting (DS-06).
    [Theory]
    [InlineData(0, 16, true, false)]
    [InlineData(2, 8, false, true)]
    [InlineData(3, 8, false, true)]
    [InlineData(4, 8, false, false)]
    [InlineData(6, 8, false, false)]
    [InlineData(6, 16, true, false)]
    public void ComparingHoldsNoMoreThanTheScaledImage(int type, int depth, bool interlaced, bool transparency)
    {
        var image = RasterImage.Read(PngSamplesTests.Builder(type, depth, interlaced, transparency, 800, 600).Build());
        using var file = new PdfFileWriter(Stream.Null, new PdfWriterOptions());
        long scaled = 0;
        long Allocated(Action write)
        {
            write();
            var before = GC.GetAllocatedBytesForCurrentThread();
            write();
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }

        var scaling = Allocated(() => scaled = image.Downsampled(500, 400, 85, null, out _)!.Encoded(file).Length);
        var decoding = Allocated(() => image.AsItIs(null));
        var writing = Allocated(() =>
        {
            var images = new ImageResources(file, To(72));
            images.Use(image, (500, 400));
            images.WriteAll();
        });

        // What is left is the streams' dictionaries and the deflaters.
        output.WriteLine($"{writing - scaling - decoding:N0} beside {scaling:N0} and {decoding:N0}, for {scaled:N0}");
        Assert.InRange(writing - scaling - decoding, 0, scaled + 100_000);
    }

    // A limit for both streams: an image is as long as its colours and its soft mask.
    [Fact]
    public void AnImagesStreamsShareTheMost()
    {
        var image = RasterImage.Read(PngSamplesTests.Builder(6, 8, false, false, 60, 40).Build());
        using var file = new PdfFileWriter(new MemoryStream(), new PdfWriterOptions());
        var encoded = image.AsItIs(null).Encoded(file);

        var same = image.AsItIs(null).Encoded(file, encoded.Length);

        Assert.Equal(encoded.Colours.Data.ToArray(), same!.Colours.Data.ToArray());
        Assert.Equal(encoded.Mask!.Data.ToArray(), same.Mask!.Data.ToArray());
        Assert.Null(image.AsItIs(null).Encoded(file, encoded.Length - 1));
        Assert.Null(image.AsItIs(null).Encoded(file, encoded.Colours.Data.Length));
        Assert.Null(image.AsItIs(null).Encoded(file, encoded.Colours.Data.Length - 1));
    }

    // Without compression, a palette's index and alpha take 2 bytes a pixel, and RGB and alpha 4 bytes for half as many.
    [Fact]
    public void AsManyBytesKeepTheFile()
    {
        var image = RasterImage.Read(new TestPngBuilder(16, 16, 3, 8).Palette((10, 90, 200), (250, 30, 60)).Transparency(9).Pixels(Random(16 * 16, 2)).Build());

        var images = Images(Document(To(150), canvas => Page(canvas, () => canvas.DrawImage(image, 0, 0, 8 * 72 / 150d, 72)), CompressionLevel.NoCompression));

        Assert.Equal([(16, 16), (16, 16)], images.Select(one => (one.Width, one.Height)));
    }

    [Fact]
    public void AnImageThatCantBeScaledIsReported()
    {
        var image = RasterImage.Read(JpegDamageTests.WithScanData(new TestJpegEncoder(80, 80, (1, 1, 1)).Build(), "1111"));
        void Draw(PdfCanvas canvas)
        {
            Page(canvas, () => canvas.DrawImage(image, 0, 0, 10, 10));
            Page(canvas, () => canvas.DrawImage(image, 0, 0, 12, 12));
        }

        var reported = new List<(RasterImage Image, string Reason)>();
        var bytes = Document(new ImageDownsampling(150, 85, (one, reason) => reported.Add((one, reason))), Draw);

        Assert.Equal(Image(Document(null, Draw)), Image(bytes));
        Assert.Null(JpegDecoder.Decode((JpegImage)image, out var problem));
        Assert.Equal([(image, problem!)], reported);
    }

    [Fact]
    public void AProfileIsSharedByScaledImages()
    {
        var bytes = Document(To(150), canvas => Page(canvas, () =>
        {
            canvas.DrawImage(RasterImage.Read(ProfiledImages.Png(Bytes(300, 300, 1), TestProfiles.DisplayP3V4)), 0, 0, 72, 72);
            canvas.DrawImage(RasterImage.Read(ProfiledImages.Png(Bytes(300, 300, 2), TestProfiles.DisplayP3V4)), 0, 100, 72, 72);
        }));

        var images = Images(bytes);
        Assert.Equal([(150, 150), (150, 150)], images.Select(image => (image.Width, image.Height)));
        var spaces = images.Select(image => Regex.Match(image.Text, "/ColorSpace (\\[/ICCBased \\d+ 0 R\\])").Groups[1].Value).ToArray();
        Assert.NotEmpty(spaces[0]);
        Assert.Equal(spaces[0], spaces[1]);
        Assert.Equal(1, Regex.Count(PdfFileStructure.Parse(bytes).Text, "/N 3 /Alternate /DeviceRGB"));
    }

    [Fact]
    public void WithoutAnAreaADrawNeedsThePixels()
    {
        var bytes = Document(To(150), canvas => Page(canvas, () => canvas.DrawImage(Png(300, 300), 0, 0, 10, 10)));
        var destination = new MemoryStream();
        using (var document = new PdfDocumentWriter(destination, new PdfWriterOptions { Downsampling = To(150) }))
        {
            var page = document.BeginPage(100, 100);
            page.Content.DrawImage(Png(300, 300), (10, 10)).DrawImage(Png(300, 300));
            document.EndPage(page);
            document.Close();
        }

        Assert.Equal(21, Assert.Single(Images(bytes)).Width);
        Assert.Equal(300, Assert.Single(Images(destination.ToArray())).Width);
    }

    // The size of the one image that a page of the draws holds.
    private static (int Width, int Height) Size(Action<PdfCanvas> draw)
    {
        var image = Assert.Single(Images(Document(To(150), canvas => Page(canvas, () => draw(canvas)))));
        return (image.Width, image.Height);
    }

    // No image may be reported.
    private static ImageDownsampling To(double resolution) => new(resolution, 85, (_, reason) => Assert.Fail(reason));

    private static byte[] Document(ImageDownsampling? downsampling, Action<PdfCanvas> draw, CompressionLevel level = CompressionLevel.Optimal)
    {
        var destination = new MemoryStream();
        using (var document = new PdfDocumentWriter(destination, new PdfWriterOptions { FileId = new byte[16], CompressionLevel = level, Downsampling = downsampling }))
        {
            draw(new PdfCanvas(document));
            document.Close();
        }

        return destination.ToArray();
    }

    private static void Page(PdfCanvas canvas, Action draw)
    {
        canvas.BeginPage(400, 400);
        canvas.PushOffset(50, 50);
        draw();
        canvas.PopOffset();
        canvas.EndPage();
    }

    private static void Through(PdfCanvas canvas, Transform transform, Action draw)
    {
        canvas.PushTransform(transform);
        draw();
        canvas.PopTransform();
    }

    private static string Image(byte[] file) => Assert.Single(Images(file)).Text;

    /// <summary>
    /// The image objects of <paramref name="file"/>, soft masks among them, by number. Their text is what they hold but for
    /// the numbers, their own and their mask's, which depend on when they are written.
    /// </summary>
    internal static List<(int Number, int Width, int Height, string Text)> Images(byte[] file)
    {
        var structure = PdfFileStructure.Parse(file);
        return Images(Enumerable.Range(1, structure.Offsets.Count - 1).Select(number => (number, structure.ObjectText(number))));
    }

    /// <summary>The same of <paramref name="objects"/>, each with its number.</summary>
    internal static List<(int Number, int Width, int Height, string Text)> Images(IEnumerable<(int Number, string Text)> objects)
    {
        var images = new List<(int, int, int, string)>();
        foreach (var (number, text) in objects)
        {
            var size = Regex.Match(text, "^\\d+ 0 obj\n<</Type /XObject /Subtype /Image /Width (\\d+) /Height (\\d+) ");
            if (size.Success)
            {
                images.Add((number, int.Parse(size.Groups[1].Value, CultureInfo.InvariantCulture), int.Parse(size.Groups[2].Value, CultureInfo.InvariantCulture), Regex.Replace(text, "^\\d+ | /SMask \\d+", "")));
            }
        }

        return images;
    }

    private static RasterImage Png(int width, int height, int seed = 0) => RasterImage.Read(Bytes(width, height, seed));

    // Noise in RGB, which takes less when it is scaled.
    private static byte[] Bytes(int width, int height, int seed) =>
        new TestPngBuilder(width, height, 2, 8).Pixels(Random(3 * width * height, 256, seed)).Build();

    private static ushort[] Random(int count, int values, int seed = 0)
    {
        var random = new Random(seed);
        return [.. Enumerable.Range(0, count).Select(_ => (ushort)random.Next(values))];
    }

    private static byte[] Noise(int width, int height, int channels) => [.. Random(width * height * channels, 256).Select(sample => (byte)sample)];
}
