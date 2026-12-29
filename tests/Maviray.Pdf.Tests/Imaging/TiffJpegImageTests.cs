using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Validation;
using Maviray.Pdf.Tests.Writer;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>JPEG pages of a TIFF whose data goes into the PDF unchanged (P4 image formats spec, TF-05): which they are, and what
/// is written.</summary>
public sealed class TiffJpegImageTests(ITestOutputHelper output)
{
    private const int White = 0;
    private const int Black = 1;
    private const int Rgb = 2;
    private const int Cmyk = 5;
    private const int YCbCr = 6;

    private const int Width = 48;

    private static readonly (byte, int, int)[] Fine = [(1, 1, 1), (2, 1, 1), (3, 1, 1)];
    private static readonly (byte, int, int)[] Coarse = [(1, 2, 2), (2, 1, 1), (3, 1, 1)];

    // Whether a page keeps its data, by what it has: each condition just met, or broken alone.
    private static readonly Dictionary<string, (bool IsKept, Func<byte[]> File)> Pages = new()
    {
        ["one strip"] = (true, () => Page(YCbCr, 3, 32, 32, Strip(32, Coarse)).Build()),
        ["one strip, higher than the page"] = (false, () => Page(YCbCr, 3, 32, 48, Strip(48, Coarse)).Build()),
        ["one strip of more rows than the page, but not its JPEG"] = (true, () => Page(YCbCr, 3, 32, 48, Strip(32, Coarse)).Build()),
        ["one tile"] = (true, () => Page(YCbCr, 3, 32, 32, Strip(32, Coarse)).Tiles(Width, 32).Build()),
        ["one tile, wider than the page"] = (false, () => Page(YCbCr, 3, 32, 32, Of(64, 32, Coarse).Build()).Tiles(64, 32).Build()),
        ["one tile, higher than the page"] = (false, () => Page(YCbCr, 3, 32, 32, Strip(48, Coarse)).Tiles(Width, 48).Build()),
        ["one tile, higher than the page, but not its JPEG"] =
            (true, () => Page(YCbCr, 3, 32, 32, Strip(32, Coarse)).Tiles(Width, 48).Build()),
        ["one strip with a channel to drop"] = (false, () => Page(Rgb, 4, 32, 32, Strip(32, [.. Fine, (4, 1, 1)])).Build()),
        ["one strip a plane"] = (false, () => Page(Rgb, 3, 32, 32, [.. Three(Strip(32, [(1, 1, 1)]))]).Planes().Build()),
        ["grey in planes"] = (true, () => Page(Black, 1, 32, 32, Strip(32, [(1, 1, 1)])).Planes().Build()),
        ["one strip of YCbCr with the ids of RGB"] = (false, () => Page(YCbCr, 3, 32, 32, Strip(32, Named("RGB"))).Build()),
        ["one strip of RGB with its ids"] = (true, () => Page(Rgb, 3, 32, 32, Strip(32, Named("RGB"))).Build()),
        ["two strips"] = (true, () => Page(YCbCr, 3, 32, 16, Strip(16, Coarse), Strip(16, Coarse, 1)).Build()),
        ["two strips, the last shorter"] = (true, () => Page(YCbCr, 3, 25, 16, Strip(16, Coarse), Strip(9, Coarse)).Build()),
        ["two strips, the last on in its MCUs"] = (true, () => Page(YCbCr, 3, 25, 16, Strip(16, Coarse), Strip(16, Coarse)).Build()),
        ["two strips, the last on below them"] = (false, () => Page(YCbCr, 3, 48, 32, Strip(32, Coarse), Strip(32, Coarse)).Build()),
        ["two tiles below one another"] =
            (false, () => Page(YCbCr, 3, 32, 32, Strip(16, Coarse), Strip(16, Coarse)).Tiles(Width, 16).Build()),
        ["strips of half an MCU"] = (false, () => Page(YCbCr, 3, 16, 8, Strip(8, Coarse), Strip(8, Coarse)).Build()),
        ["strips of one lower MCU"] =
            (true, () => Page(YCbCr, 3, 16, 8, [.. Two(Strip(8, [(1, 2, 1), (2, 1, 1), (3, 1, 1)]))]).Build()),
        ["grey strips of a block, with factors of 2"] = (true, () => Page(Black, 1, 16, 8, [.. Two(Strip(8, [(1, 2, 2)]))]).Build()),
        ["extended strips"] = (false, () => Page(Black, 1, 16, 8, [.. Two(Grey(8).Frame(0xC1).Build())]).Build()),
        ["progressive strips"] =
            (false, () => Page(Black, 1, 16, 8, [.. Two(Grey(8).Frame(0xC2).Scan([0], 0, 0).Scan([0], 1).Build())]).Build()),
        ["strips with a restart interval"] = (false, () => Page(Black, 1, 16, 8, [.. Two(Grey(8).RestartInterval(2).Build())]).Build()),
        ["strips with an interval that they don't reach"] =
            (false, () => Page(Black, 1, 16, 8, [.. Two(Grey(8).RestartInterval(99).Build())]).Build()),
        ["strips of a scan for each component"] =
            (false, () => Page(YCbCr, 3, 32, 16, [.. Two(Of(Width, 16, Coarse).Scan([0]).Scan([1]).Scan([2]).Build())]).Build()),
        ["other quantizers in the second strip"] =
            (false, () => Page(Black, 1, 16, 8, Grey(8).Build(), Grey(8).Quantizer(0, 5).Build()).Build()),
        ["another code table in the second strip"] =
            (false, () => Page(Black, 1, 16, 8, Grey(8).Build(), Grey(8).HuffmanTables(0, 1, 1).Build()).Build()),
        ["a second strip that is shorter than the first one's tables"] = (false, () => Page(
            Black, 1, 16, 8, Grey(8).HuffmanTables(0, 1, 1).Build(), Grey(8).Build()).Build()),
        ["other factors in the second strip"] = (false, () => Page(
            YCbCr, 3, 32, 16, Strip(16, Coarse), Strip(16, [(1, 2, 1), (2, 1, 1), (3, 1, 1)])).Build()),
        ["other ids in the second strip"] = (false, () => Page(Black, 1, 16, 8, Grey(8).Build(), Strip(8, [(2, 1, 1)])).Build()),
        ["strips of 65,535 MCUs"] = (true, () => Large(255 * 8, 257 * 8)),
        ["strips of 65,536 MCUs"] = (false, () => Large(256 * 8, 256 * 8)),
        ["65,535 rows in strips"] = (true, () => High(65_535)),
        ["65,536 rows in strips"] = (false, () => High(65_536)),
    };

    public static TheoryData<string> PageNames => [.. Pages.Keys];

    // The encoder writes the tables first, where the page's are put.
    [Theory]
    [InlineData("baseline")]
    [InlineData("extended")]
    [InlineData("progressive")]
    [InlineData("restarts")]
    [InlineData("a scan for each component")]
    public void TheCompressedDataIsTheFiles(string kind)
    {
        TestJpegEncoder Picture() => kind switch
        {
            "extended" => Of(45, 37, Coarse).Frame(0xC1).Quantizer(0, 4, sixteenBits: true),
            "progressive" => Of(45, 37, Coarse).Frame(0xC2).Scan([0, 1, 2], 0, 0, 0, 1).Scan([0], 1, 63, 0, 2).Scan([2], 1).Scan([1], 1)
                .Scan([0], 1, 63, 2, 1).Scan([0, 1, 2], 0, 0, 1, 0).Scan([0], 1, 63, 1, 0),
            "restarts" => Of(45, 37, Coarse).RestartInterval(2),
            "a scan for each component" => Of(45, 37, Coarse).Scan([0]).Scan([1]).Scan([2]),
            _ => Of(45, 37, Coarse),
        };
        var jpeg = Picture().Build();
        var metadata = new TestJpegBuilder().Jfif(x: 200, y: 200).Exif(6).Adobe(0).App(13, 1, 2, 3).Comment("hello").Build()[2..];
        var page = TestTiffJpegs.Page(45, 37, YCbCr, 3).Segments(TestTiffJpegs.WithoutTables(Picture().Prefix(metadata).Build()))
            .Bytes(TestTiffJpegs.JpegTables, TestTiffJpegs.Tables(jpeg));
        byte[][] files = [page.Build(), page.Tiles(45, 37).Build()];

        foreach (var file in files)
        {
            var image = Assert.IsType<TiffJpegImage>(TiffImage.Read(file));
            var streams = image.AsItIs(null);

            Assert.Equal(Entries(45, 37, "/DeviceRGB"), Serialized.Of(streams.Colours.Dictionary));
            Assert.Equal(new PdfName("DCTDecode"), streams.Colours.EncodedWith);
            Assert.Null(streams.Mask);
            Assert.Equal(jpeg, streams.Colours.Data.ToArray());
            Assert.Equal((1, 96, 96), (image.Orientation, image.HorizontalResolution, image.VerticalResolution));
            Assert.Equal(Entries(45, 37, "[/ICCBased 7 0 R]"), Serialized.Of(image.AsItIs(new PdfReference(7)).Colours.Dictionary));
        }

        var saved = Poppler.SaveImages(Saved(files), "-j");
        Assert.Equal(files.Select(_ => ".jpg"), saved.Select(Path.GetExtension));
        Assert.All(saved, path => Assert.Equal(jpeg, File.ReadAllBytes(path)));
        AssertNear(Pillow.ReadRaw(saved[0]).Samples, JpegDecoderTests.Rows(JpegDecoderTests.Decoded(jpeg)), 5, 0.5);
    }

    // Eleven strips, so that the markers' numbers come round, the last with fewer rows.
    [Theory]
    [InlineData(Black, 1, 1, 1)]
    [InlineData(Black, 1, 1, 2)]
    [InlineData(Black, 1, 1, 9)]
    [InlineData(Black, 2, 2, 1)]
    [InlineData(Rgb, 1, 1, 2)]
    [InlineData(Cmyk, 1, 1, 1)]
    [InlineData(YCbCr, 1, 1, 9)]
    [InlineData(YCbCr, 2, 1, 2)]
    [InlineData(YCbCr, 4, 1, 1)]
    [InlineData(YCbCr, 1, 2, 1)]
    [InlineData(YCbCr, 2, 2, 1)]
    [InlineData(YCbCr, 2, 2, 2)]
    [InlineData(YCbCr, 2, 2, 9)]
    public void StripsAreJoined(int photometric, int across, int down, int mcuRows)
    {
        const int Across = 45;
        const int Strips = 11;
        var channels = photometric switch { Cmyk => 4, Black => 1, _ => 3 };
        (byte, int, int)[] components =
            [(1, across, down), .. Enumerable.Range(2, channels - 1).Select(id => ((byte)id, 1, 1))];
        var (mcuWidth, mcuHeight) = channels == 1 ? (8, 8) : (8 * across, 8 * down);
        var rows = mcuHeight * mcuRows;
        var height = ((Strips - 1) * rows) + 5;
        var strips = Enumerable.Range(0, Strips)
            .Select(i => Of(Across, i == Strips - 1 ? 5 : rows, components, i).Build()).ToArray();
        var file = TestTiffJpegs.Page(Across, height, photometric, channels).Strips(rows)
            .Segments([.. strips.Select(TestTiffJpegs.WithoutTables)])
            .Bytes(TestTiffJpegs.JpegTables, TestTiffJpegs.Tables(strips[0])).Build();

        var image = Assert.IsType<TiffJpegImage>(TiffImage.Read(file));

        var parts = strips.Select(JpegEncoderTests.Segments).ToList();
        var interval = (Across + mcuWidth - 1) / mcuWidth * mcuRows;
        byte[] expected =
        [
            0xFF, 0xD8,
            .. parts[0].SkipLast(1).SelectMany(part => Segment(
                part.Marker, part.Marker == 0xC0 ? [8, (byte)(height >> 8), (byte)height, .. part.Payload[3..]] : part.Payload)),
            .. Segment(0xDD, [(byte)(interval >> 8), (byte)interval]),
            .. Segment(0xDA, parts[0][^1].Payload),
            .. parts[0][^1].Data,
            .. parts.Skip(1).SelectMany((part, i) => (byte[])[0xFF, (byte)(0xD0 + (i % 8)), .. part[^1].Data]),
            0xFF, 0xD9,
        ];
        Assert.Equal(expected, image.AsItIs(null).Colours.Data.ToArray());

        // Beside a joint, coarser chroma is mixed with that of the next strip.
        var joined = JpegDecoder.Decode(image.Jpeg, photometric == YCbCr ? JpegColours.YCbCr : JpegColours.AsStored);
        var (pixels, alone) = (JpegDecoderTests.Rows(joined), image.Decode().Colour);
        for (var y = 0; y < height; y++)
        {
            if (down == 1 || channels == 1 || (y % rows >= down && y % rows < rows - down))
            {
                var row = new Range(y * Across * channels, (y + 1) * Across * channels);
                Assert.Equal(alone[row], pixels[row]);
            }
        }

        // Pillow takes any three components for YCbCr.
        if (photometric != Rgb)
        {
            AssertNear(Pillow.ReadRaw(GeneratedFiles.SaveAs(expected, ".jpg")).Samples, pixels, 5, 0.5);
        }
    }

    [Theory]
    [MemberData(nameof(PageNames))]
    public void EveryConditionCounts(string name)
    {
        var (isKept, file) = Pages[name];

        var image = TiffImage.Read(file());

        Assert.Equal(isKept ? typeof(TiffJpegImage) : typeof(TiffLossyImage), image.GetType());
        if (image is TiffJpegImage { Jpeg: var jpeg })
        {
            var samples = JpegDecoder.Decode(jpeg, JpegColours.AsStored);
            Assert.Equal((image.PixelWidth, image.PixelHeight), (jpeg.PixelWidth, jpeg.PixelHeight));
            Assert.Equal((image.PixelWidth, image.PixelHeight, image.Layout.Channels), (samples.Width, samples.Height, samples.Channels));
        }
    }

    // Flat pages, whatever ids and markers their JPEG has.
    [Fact]
    public void TheTagDecidesTheColours()
    {
        byte[] none = [];
        var jfif = new TestJpegBuilder().Jfif().Build()[2..];
        byte[] Adobe(byte transform) => new TestJpegBuilder().Adobe(transform).Build()[2..];
        var red = (byte[])[200, 60, 20];
        var ink = (byte[])[10, 250, 240, 5];
        (int Photometric, byte[] Ids, byte[] Markers, byte[] Stored, byte[] Shown, string Entry)[] pages =
        [
            (White, [1], none, [40], [215], " /Decode [1 0]"),
            (Black, [1], jfif, [40], [40], ""),
            (Rgb, [0, 1, 2], none, red, red, " /DecodeParms <</ColorTransform 0>>"),
            (Rgb, [1, 2, 3], jfif, red, red, " /DecodeParms <</ColorTransform 0>>"),
            (Rgb, [1, 2, 3], Adobe(1), red, red, " /DecodeParms <</ColorTransform 0>>"),
            (Rgb, [.. "RGB"u8], none, red, red, " /DecodeParms <</ColorTransform 0>>"),
            (Cmyk, [1, 2, 3, 4], none, ink, ink, ""),
            (Cmyk, [1, 2, 3, 4], Adobe(0), ink, ink, ""),
            (Cmyk, [.. "CMYK"u8], Adobe(2), ink, ink, ""),
            (YCbCr, [0, 1, 2], none, [97, 84, 201], red, ""),
            (YCbCr, [1, 2, 3], jfif, [97, 84, 201], red, ""),
            (YCbCr, [1, 2, 3], Adobe(0), [97, 84, 201], red, ""),
            (YCbCr, [.. "RGB"u8], none, [97, 84, 201], red, ""),
        ];
        var files = pages.Select(page =>
        {
            var jpeg = TestTiffJpegs.Holding(Width, 32, (_, _, channel) => page.Stored[channel], page.Ids).Prefix(page.Markers);
            return TestTiffJpegs.Page(Width, 32, page.Photometric, page.Ids.Length).Segments(jpeg.Build()).Build();
        }).ToArray();

        foreach (var (page, file) in pages.Zip(files))
        {
            var image = TiffImage.Read(file);
            var space = page.Photometric switch { White or Black => "/DeviceGray", Cmyk => "/DeviceCMYK", _ => "/DeviceRGB" };

            Assert.Equal(page.Photometric == YCbCr && page.Ids[0] == 'R', image is TiffLossyImage);
            Assert.Equal(Entries(Width, 32, space, page.Entry), Serialized.Of(image.AsItIs(null).Colours.Dictionary));
        }

        var path = Saved(files);
        Qpdf.CheckStructure(path);
        foreach (var (page, saved) in pages.Zip(Poppler.SaveImages(path)))
        {
            var samples = Pillow.ReadPage(saved, 1).Samples;
            Assert.Equal(Width * 32 * page.Shown.Length, samples.Length);
            AssertNear([.. Enumerable.Range(0, samples.Length).Select(i => page.Shown[i % page.Shown.Length])], samples, 3, 3);
        }
    }

    [Theory]
    [InlineData("landscape-grey.jpg", Black)]
    [InlineData("landscape-grey.jpg", White)]
    [InlineData("landscape-444.jpg", YCbCr)]
    [InlineData("texture-420.jpg", YCbCr)]
    [InlineData("landscape-cmyk.jpg", Cmyk)]
    [InlineData("rgb", Rgb)]
    public void ItScalesAsAJpegDoes(string name, int photometric)
    {
        var file = name == "rgb" ? Of(480, 360, Fine).Adobe(0).Build() : TestImages.Bytes(name);
        var jpeg = JpegImage.Read(file);
        var page = TiffImage.Read(
            TestTiffJpegs.Page(jpeg.PixelWidth, jpeg.PixelHeight, photometric, jpeg.Components).Segments(file).Build());
        var (width, height) = (jpeg.PixelWidth / 3, jpeg.PixelHeight / 2);
        var expected = jpeg.Downsampled(width, height, 70, null, out _)!.Colours;

        Assert.IsType<TiffJpegImage>(page);
        Assert.Same(page, page.WithExactPixels);
        var actual = page.Downsampled(width, height, 70, null, out var problem)!;

        Assert.Null(problem);
        Assert.Null(actual.Mask);
        Assert.Equal(expected.Data.ToArray(), actual.Colours.Data.ToArray());
        Assert.Equal(new PdfName("DCTDecode"), actual.Colours.EncodedWith);
        var space = photometric switch { White or Black => "/DeviceGray", Cmyk => "/DeviceCMYK", _ => "/DeviceRGB" };
        Assert.Equal(
            Entries(width, height, space, photometric == White ? " /Decode [1 0]" : ""), Serialized.Of(actual.Colours.Dictionary));
    }

    [Fact]
    public void DamageShowsOnlyWhenItIsScaled()
    {
        var file = Page(Black, 1, 80, 80, JpegDamageTests.WithScanData(Grey(80).Build(), "1111")).Build();
        var seen = new List<Diagnostic>();
        byte[] Drawn(Action<SettingsBuilder> settings) => Document.Create(document =>
        {
            document.Settings(content => settings(content.OnDiagnostic(seen.Add)));
            document.Page(page => page.Content().Width(10).Image(file));
        }).ToBytes();

        var asItIs = Drawn(_ => { });
        Assert.Empty(seen);
        var scaled = Drawn(settings => settings.DownsampleImages(72));

        Assert.Equal(asItIs.Length, scaled.Length);
        var diagnostic = Assert.Single(seen);
        Assert.Equal(DiagnosticKind.ImageNotDownsampled, diagnostic.Kind);
        Assert.Equal(
            "The TIFF of 48 \u00D7 80 pixels is written as it is, not downsampled: the data of scan 1 ends in MCU 1 of 60.",
            diagnostic.Message);
    }

    // The data is far too short, which nobody asks here.
    [Fact]
    public void TheLimitCountsOnlyWhatIsDecoded()
    {
        const int Side = 20_000;
        const int Rows = 200;
        const string Refused = "The TIFF takes 400,000,000 bytes decoded, more than the 268,435,456 the library decodes.";
        static byte[] Jpeg(int height, byte marker = 0xC0) =>
            new TestJpegBuilder().Tables().Frame(Side, height, 1, marker).Scan(1, 2, 3).End().Build();
        static TestTiffBuilder Whole(params byte[][] segments) => TestTiffJpegs.Page(Side, Side, Black, 1).Segments(segments);
        TiffImage.Read(Page(Black, 1, 16, 8, [.. Two(Grey(8).Build())]).Build());

        foreach (var file in new[]
        {
            Whole(Jpeg(Side)).Build(), Whole([.. Enumerable.Repeat(Jpeg(Rows), Side / Rows)]).Strips(Rows).Build(),
        })
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            var image = TiffImage.Read(file);
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            output.WriteLine($"{file.Length:N0} bytes, {allocated:N0} allocated");
            Assert.IsType<TiffJpegImage>(image);
            Assert.InRange(allocated, 0, 50_000 + (20L * file.Length));
            Assert.Null(image.Downsampled(100, 100, 85, null, out var problem));
            Assert.EndsWith("more than the 268,435,456 the library allows", problem, StringComparison.Ordinal);
        }

        foreach (var file in new[]
        {
            Whole([.. Enumerable.Repeat(Jpeg(Rows), Side / Rows)]).Tiles(Side, Rows).Build(),
            Whole([.. Enumerable.Repeat(Jpeg(Rows, 0xC1), Side / Rows)]).Strips(Rows).Build(),
        })
        {
            Assert.Equal(Refused, Assert.Throws<NotSupportedException>(() => TiffImage.Read(file)).Message);
        }
    }

    // A strip's kind shows without decoding it, and so does that it isn't one of the page's.
    [Fact]
    public void AWrongStripIsRefusedAsBefore()
    {
        var file = Page(Black, 1, 24, 8, Grey(8).Build(), Grey(8).Build(), Grey(16).Build()).Build();
        var lossless = Page(Black, 1, 24, 8, Grey(8).Build(), Grey(8).Build(), Grey(8).Frame(0xC3).Build()).Build();

        Assert.Equal(
            "The TIFF is damaged: its strip 3 is a JPEG of 48 by 16 pixels, not 48 by 8.",
            Assert.Throws<InvalidDataException>(() => TiffImage.Read(file)).Message);
        Assert.Equal(
            "The TIFF's strip 3 can't be read. The JPEG is lossless (SOF3), which PDF can't hold.",
            Assert.Throws<NotSupportedException>(() => TiffImage.Read(lossless)).Message);
    }

    [Theory]
    [InlineData(PdfConformance.PdfA2b, "2b")]
    [InlineData(PdfConformance.PdfA3b, "3b")]
    public void PdfATakesJpegPages(PdfConformance conformance, string flavour)
    {
        byte[] Drawn(params byte[][] files) => Document.Create(document =>
        {
            document.Settings(settings => settings.Conformance(conformance));
            document.Page(page => page.Content().Column(column => files.ToList().ForEach(file => column.Item().Width(60).Image(file))));
        }).ToBytes();

        VeraPdf.Check(
            GeneratedFiles.Save(Drawn(
                Page(Rgb, 3, 32, 32, Strip(32, Fine)).Build(),
                Page(White, 1, 32, 32, Strip(32, [(1, 1, 1)])).Build(),
                Page(YCbCr, 3, 32, 32, Strip(32, Coarse)).Build(),
                Page(YCbCr, 3, 32, 16, Strip(16, Coarse), Strip(16, Coarse, 1)).Build(),
                Page(Black, 1, 32, 32, Strip(32, [(1, 1, 1)])).Bytes(34_675, TestProfiles.Grey).Build())),
            flavour);
        var error = Assert.Throws<InvalidOperationException>(
            () => Drawn(Page(Cmyk, 4, 32, 32, Strip(32, [.. Fine, (4, 1, 1)])).Build()));
        Assert.Contains($"PDF/A-{flavour} doesn't allow the CMYK TIFF of 48 \u00D7 32 pixels", error.Message, StringComparison.Ordinal);
    }

    private static string Entries(int width, int height, string colourSpace, string more = "") =>
        $"<</Type /XObject /Subtype /Image /Width {width} /Height {height} /ColorSpace {colourSpace} /BitsPerComponent 8{more}>>";

    private static string Saved(byte[][] files) => GeneratedFiles.Save(Document.Create(document => document.Page(page =>
        page.Content().Column(column => files.ToList().ForEach(file => column.Item().Width(30).Image(file))))).ToBytes());

    private static TestTiffBuilder Page(int photometric, int channels, int height, int rows, params byte[][] strips) =>
        TestTiffJpegs.Page(Width, height, photometric, channels).Strips(rows).Segments(strips);

    private static byte[][] Two(byte[] strip) => [strip, strip];

    private static byte[][] Three(byte[] strip) => [strip, strip, strip];

    private static (byte, int, int)[] Named(string ids) => [.. ids.Select(id => ((byte)id, 1, 1))];

    private static byte[] Strip(int height, (byte, int, int)[] components, int number = 0) => Of(Width, height, components, number).Build();

    private static TestJpegEncoder Grey(int height) => Of(Width, height, [(1, 1, 1)]);

    // A picture of its own for each number.
    private static TestJpegEncoder Of(int width, int height, (byte, int, int)[] components, int number = 0)
    {
        var encoder = new TestJpegEncoder(width, height, components);
        var random = new Random(number);
        for (var component = 0; component < components.Length; component++)
        {
            for (var block = 0; block < encoder.BlockCount(component); block++)
            {
                encoder.Coefficient(component, block, 0, random.Next(-80, 81))
                    .Coefficient(component, block, 1 + random.Next(63), random.Next(-20, 21));
            }
        }

        return encoder;
    }

    // Two strips, of which the second has one row of MCUs.
    private static byte[] Large(int width, int rows) => TestTiffJpegs.Page(width, rows + 8, Black, 1).Strips(rows).Segments(
        new TestJpegEncoder(width, rows, (1, 1, 1)).Empty().Build(), new TestJpegEncoder(width, 8, (1, 1, 1)).Empty().Build()).Build();

    private static byte[] High(int height) => TestTiffJpegs.Page(8, height, Black, 1).Strips(32_768).Segments(
        new TestJpegEncoder(8, 32_768, (1, 1, 1)).Build(), new TestJpegEncoder(8, height - 32_768, (1, 1, 1)).Build()).Build();

    private static byte[] Segment(byte marker, byte[] payload) =>
        [0xFF, marker, (byte)((payload.Length + 2) >> 8), (byte)(payload.Length + 2), .. payload];

    private void AssertNear(byte[] expected, byte[] actual, int most, double mean)
    {
        Assert.Equal(expected.Length, actual.Length);
        var differences = expected.Zip(actual, (one, other) => Math.Abs(one - other)).ToList();
        output.WriteLine($"{differences.Max()} at most and {differences.Average():0.00} on average");
        Assert.InRange(differences.Max(), 0, most);
        Assert.InRange(differences.Average(), 0, mean);
    }
}
