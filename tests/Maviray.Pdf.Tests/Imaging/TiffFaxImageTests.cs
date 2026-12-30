using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Validation;
using Maviray.Pdf.Tests.Writer;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>Fax pages in a PDF (P4 image formats spec, TF-04): their own data where every viewer reads it, and Group 4 data
/// otherwise.</summary>
public sealed class TiffFaxImageTests
{
    private const int White = 0;
    private const int Black = 1;
    private const int Palette = 3;
    private const int Width = 217;
    private const int Height = 23;
    private const string End = TestFaxEncoder.LineEnd;

    public static TheoryData<string> Kinds => [.. TestFax.Kinds.Keys];

    [Theory]
    [MemberData(nameof(Kinds))]
    public void APageInOneStripKeepsItsData(string kind)
    {
        var samples = TiffFaxDataTests.Picture(Width, Height);
        var parameters = kind switch
        {
            "huffman" => "/K 0 /Columns 217 /Rows 23 /EncodedByteAlign true",
            _ when kind.StartsWith("group 4", StringComparison.Ordinal) => "/K -1 /Columns 217 /Rows 23",
            _ when kind.Contains("two dimensions", StringComparison.Ordinal) => "/K 4 /Columns 217 /Rows 23",
            _ => "/K 0 /Columns 217 /Rows 23",
        } + " /EndOfBlock false";
        var files = new List<byte[]>();
        foreach (var photometric in new[] { White, Black })
        {
            foreach (var fax in new[] { TestFax.Kinds[kind], TestFax.Kinds[kind] with { Turned = true } })
            {
                // Up to the last byte of the last row, whose other bits are 0 whether or not an end follows.
                var data = TestFaxEncoder.Encode([.. samples.Chunk(Width)], fax with { Turned = false, Ends = false });
                files.Add(new TestTiffBuilder().Page(Width, Height, 1, photometric, samples).Fax(fax).Build());

                var streams = TiffImage.Read(files[^1]).AsItIs(null);

                Assert.Equal(
                    Entries(Width, Height, parameters + (photometric == Black ? " /BlackIs1 true" : "")),
                    Serialized.Of(streams.Colours.Dictionary));
                Assert.Equal(new PdfName("CCITTFaxDecode"), streams.Colours.EncodedWith);
                Assert.Equal(data, streams.Colours.Data.ToArray());
                Assert.Null(streams.Mask);
            }
        }

        // A tile of the page's width goes on below it. In the last byte, that can be the start of its next row.
        var tile = TiffImage.Read(
            new TestTiffBuilder().Page(Width, Height, 1, White, samples).Fax(TestFax.Kinds[kind]).Tiles(Width, 32).Build());
        var rows = TestFaxEncoder.Encode([.. samples.Chunk(Width)], TestFax.Kinds[kind] with { Ends = false });
        Assert.Equal(Entries(Width, Height, parameters), Serialized.Of(tile.AsItIs(null).Colours.Dictionary));
        Assert.Equal(rows[..^1], tile.AsItIs(null).Colours.Data[..^1].ToArray());
        Assert.Equal(rows.Length, tile.AsItIs(null).Colours.Data.Length);

        PopplerReads([files[0], files[2]]);
    }

    [Fact]
    public void EveryOtherPageIsCodedAgain()
    {
        const int Wide = 64;
        string Runs(params int[] runs) => string.Concat(runs.Select((run, i) => TestFaxEncoder.Run(i % 2 == 1, run)));
        TestTiffBuilder Picture() =>
            new TestTiffBuilder().Page(Width, Height, 1, White, TiffFaxDataTests.Picture(Width, Height)).Fax(TestFax.Kinds["group 4"]);
        TestTiffBuilder Codes(int compression, string bits) =>
            new TestTiffBuilder().Page(Wide, 2, 1, Black).Fax(new TestFax(compression)).Segments(TestFaxEncoder.Bytes(bits));
        byte[][] files =
        [
            Picture().Strips(7).Build(),
            Picture().Tiles(64, 32).Build(),
            Picture().Tiles(224, 32).Build(),
            Codes(4, "1" + End + End).Build(),
            Codes(3, Runs(10, 54) + End + End).Build(),
            Codes(3, Runs(0) + TestFaxEncoder.Code(true, Wide) + End + Runs(Wide)).Build(),
            Codes(3, Runs(5, 0, 59) + End + Runs(3, 61)).Build(),
            Codes(4, "001" + Runs(4, 60) + "0001").Build(),
        ];

        foreach (var file in files)
        {
            var image = TiffImage.Read(file);
            var streams = image.AsItIs(null);

            Assert.Equal(
                Entries(image.PixelWidth, image.PixelHeight, $"/K -1 /Columns {image.PixelWidth} /Rows {image.PixelHeight}"),
                Serialized.Of(streams.Colours.Dictionary));
            Assert.Equal(new PdfName("CCITTFaxDecode"), streams.Colours.EncodedWith);
            Assert.Null(streams.Mask);
        }

        PopplerReads(files);
    }

    // PDFium and pdf.js show fax data wrong from 65,536 pixels a side on, and poppler's pdfimages under a palette.
    [Fact]
    public void ALargePageIsWrittenAsItsPixels()
    {
        const string Parameters = "/K -1 /Columns 64 /Rows 65535 /EndOfBlock false";
        ImageStreams Of(int width, int height, Func<TestTiffBuilder, TestTiffBuilder> change)
        {
            // All rows white, by the row above.
            var data = new byte[(height + 7) / 8];
            Array.Fill(data, (byte)0xFF);
            var file = change(new TestTiffBuilder().Page(width, height, 1, White)).Fax(TestFax.Kinds["group 4"]);
            return TiffImage.Read(file.Segments([.. Enumerable.Repeat(data, height > 65_536 ? 2 : 1)]).Build()).AsItIs(null);
        }

        Assert.Equal(Entries(64, 65_535, Parameters), Serialized.Of(Of(64, 65_535, page => page).Colours.Dictionary));
        foreach (var (width, height) in new[] { (64, 65_536), (65_536, 16) })
        {
            var streams = Of(width, height, page => page);

            Assert.Equal(Entries(width, height, null), Serialized.Of(streams.Colours.Dictionary));
            Assert.Null(streams.Colours.EncodedWith);
            Assert.Equal(width / 8 * height, streams.Colours.Data.Length);
            Assert.False(streams.Colours.Data.Span.ContainsAnyExcept((byte)0xFF));
        }

        var colours = new TestTiffBuilder().Page(16, 2, 1, Palette, [.. Enumerable.Range(0, 32).Select(i => i / 8 % 2)])
            .Field(320, 3, 0x1200, 0xFF00, 0, 0x5600, 0, 0x9A00).Fax(TestFax.Kinds["group 4"]);
        var image = TiffImage.Read(colours.Build()).AsItIs(null).Colours;
        Assert.Equal(
            "<</Type /XObject /Subtype /Image /Width 16 /Height 2 /ColorSpace [/Indexed /DeviceRGB 1 <120000FF569A>] /BitsPerComponent 1>>",
            Serialized.Of(image.Dictionary));
        Assert.Equal([0, 0xFF, 0, 0xFF], image.Data.ToArray());
    }

    // The standard resolution of a fax has twice as many pixels across as down.
    [Fact]
    public void APageFromAFaxMachineIsDrawnInItsProportions()
    {
        const int Across = 1_216;
        const int Down = 330;
        var file = new TestTiffBuilder().Page(Across, Down, 1, White, TiffFaxDataTests.Picture(Across, Down))
            .Fax(TestFax.Kinds["group 3, no end"] with { Turned = true }).Field(282, 5, 204, 1).Field(283, 5, 98, 1).Build();

        var path = GeneratedFiles.Save(
            Document.Create(document => document.Page(page => page.Content().Row(row => row.Auto().Tiff(file, 1)))).ToBytes());

        var image = Assert.Single(Poppler.ListImages(path));
        Assert.Equal((Across, Down, "gray", 1, "ccitt"), (image.Width, image.Height, image.Color, image.BitsPerComponent, image.Encoding));
        Assert.Equal((204, 98), (image.XPpi, image.YPpi));
    }

    [Fact]
    public void AScanTakesNoMoreRoomThanItsFile()
    {
        const int Pages = 60;
        var file = Scan(Pages, 1_654, 2_339, 200);

        var pdf = Document.Create(document =>
        {
            for (var number = 1; number <= Pages; number++)
            {
                var page = number;
                document.Page(content => content.Margin(0).Content().Tiff(file, page));
            }
        }).ToBytes();

        Assert.InRange(pdf.Length, file.Length / 2, file.Length + (Pages * 2_048));
        var images = Poppler.ListImages(GeneratedFiles.Save(pdf));
        Assert.Equal(Enumerable.Range(1, Pages), images.Select(image => image.Page));
        Assert.All(images, image => Assert.Equal((1_654, 2_339, "ccitt"), (image.Width, image.Height, image.Encoding)));
    }

    // Grey at half the size is larger than the fax data of text, and smaller than that of noise.
    [Fact]
    public void AScanIsScaledOnlyWhereThatIsSmaller()
    {
        var noise = new byte[125 * 1_000];
        new Random(254).NextBytes(noise);
        var grain = new TestTiffBuilder().Page(1_000, 1_000, 1, White).Compression(4)
            .Segments(Group4Encoder.Encode(noise, 1_000, 1_000)).Build();
        var text = Scan(1, 1_000, 1_000, 72);

        var path = GeneratedFiles.Save(Document.Create(document =>
        {
            document.Settings(settings => settings.DownsampleImages(150));
            document.Page(page => page.Content().Column(column =>
            {
                column.Item().Width(240).Tiff(text, 1);
                column.Item().Width(240).Tiff(grain, 1);
            }));
        }).ToBytes());

        Assert.Equal(
            [(1_000, 1_000, 1, "ccitt"), (500, 500, 8, "image")],
            Poppler.ListImages(path).Select(image => (image.Width, image.Height, image.BitsPerComponent, image.Encoding)));
    }

    [Theory]
    [InlineData(PdfConformance.PdfA2b, "2b")]
    [InlineData(PdfConformance.PdfA3b, "3b")]
    public void PdfATakesFaxPages(PdfConformance conformance, string flavour)
    {
        TestTiffBuilder Of(int photometric) =>
            new TestTiffBuilder().Page(Width, Height, 1, photometric, TiffFaxDataTests.Picture(Width, Height));
        byte[][] files =
        [
            .. TestFax.Kinds.Values.Select(fax => Of(Black).Fax(fax).Build()),
            Of(White).Fax(TestFax.Kinds["group 4"]).Strips(5).Build(),
            Of(White).Fax(TestFax.Kinds["group 4"]).Bytes(34_675, TestProfiles.Grey).Build(),
        ];

        var path = GeneratedFiles.Save(Document.Create(document =>
        {
            document.Settings(settings => settings.Conformance(conformance));
            document.Page(page => page.Content().Column(column => files.ToList().ForEach(file => column.Item().Width(100).Tiff(file, 1))));
        }).ToBytes());

        VeraPdf.Check(path, flavour);
    }

    [Fact]
    public void AGreyProfileGivesTheColours()
    {
        var file = new TestTiffBuilder().Page(Width, Height, 1, White, TiffFaxDataTests.Picture(Width, Height))
            .Fax(TestFax.Kinds["group 4"]).Bytes(34_675, TestProfiles.Grey).Build();

        var dictionary = Serialized.Of(TiffImage.Read(file).AsItIs(new PdfReference(7)).Colours.Dictionary);

        Assert.Contains(" /ColorSpace [/ICCBased 7 0 R] /BitsPerComponent 1 /DecodeParms <<", dictionary, StringComparison.Ordinal);
    }

    // That T4Options tell two apart is in TiffImageTests.
    [Fact]
    public void TheOrderOfTheBitsDoesntTellTwoPagesApart()
    {
        TiffImage Of(bool turned) => TiffImage.Read(new TestTiffBuilder()
            .Page(Width, Height, 1, White, TiffFaxDataTests.Picture(Width, Height))
            .Fax(TestFax.Kinds["group 4"] with { Turned = turned }).Build());

        Assert.Equal(Of(false).Digest, Of(true).Digest);
    }

    private static string Entries(int width, int height, string? parameters) =>
        $"<</Type /XObject /Subtype /Image /Width {width} /Height {height} /ColorSpace /DeviceGray /BitsPerComponent 1"
        + (parameters is null ? ">>" : $" /DecodeParms <<{parameters}>>>>");

    // The pages' pixels, as poppler reads them from a PDF, are those of the files.
    private static void PopplerReads(byte[][] files)
    {
        var path = GeneratedFiles.Save(Document.Create(document => document.Page(page => page.Content().Column(column =>
            files.ToList().ForEach(file => column.Item().Width(100).Tiff(file, 1))))).ToBytes());

        Qpdf.CheckStructure(path);
        Assert.All(Poppler.ListImages(path), image => Assert.Equal("ccitt", image.Encoding));
        foreach (var (file, saved) in files.Zip(Poppler.SaveImages(path)))
        {
            var (image, read) = (TiffImage.Read(file), Pillow.ReadPage(saved, 1));
            var row = new ushort[image.PixelWidth];
            var samples = image.Samples();

            Assert.Equal(("L", image.PixelWidth, image.PixelHeight), (read.Mode, read.Width, read.Height));
            for (var y = 0; y < image.PixelHeight; y++)
            {
                samples.CopyRow(y, row, []);
                Assert.Equal(row.Select(sample => (byte)sample), read.Samples.Skip(y * row.Length).Take(row.Length));
            }
        }
    }

    // Pages of lines of text, each its own, in Group 4 data of one strip.
    private static byte[] Scan(int pages, int width, int height, int resolution)
    {
        const int LineHeight = 40;
        var file = new TestTiffBuilder();
        var rowBytes = (width + 7) / 8;
        for (var page = 0; page < pages; page++)
        {
            var random = new Random(page);
            var rows = new byte[rowBytes * height];
            Array.Fill(rows, (byte)0xFF);
            for (var line = LineHeight; line + (2 * LineHeight) < height; line += LineHeight)
            {
                // A letter is up to three strokes, 3 pixels wide and 20 rows high, each upright or slanted.
                for (var letter = 100; letter + 120 < width; letter += 13 + random.Next(6))
                {
                    for (var stroke = random.Next(4); stroke > 0; stroke--)
                    {
                        var (left, slant) = (letter + random.Next(8), random.Next(-3, 4));
                        for (var row = 0; row < 20; row++)
                        {
                            for (var x = left + (row * slant / 8); x < left + (row * slant / 8) + 3; x++)
                            {
                                rows[((line + row) * rowBytes) + (x / 8)] &= (byte)~(0x80 >> (x % 8));
                            }
                        }
                    }
                }
            }

            file.Page(width, height, 1, White).Compression(4).Segments(Group4Encoder.Encode(rows, width, height))
                .Field(282, 5, resolution, 1).Field(283, 5, resolution, 1);
        }

        return file.Build();
    }
}
