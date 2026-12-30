using System.Buffers.Binary;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// TIFF pages whose strips or tiles are JPEGs, read (P4 image formats spec, TF-05): their pixels, whose colours the page's
/// fields give and no marker does, and what is refused or damaged.
/// </summary>
public sealed class TiffJpegDataTests
{
    private const int White = 0;
    private const int Black = 1;
    private const int Rgb = 2;
    private const int Palette = 3;
    private const int Cmyk = 5;
    private const int YCbCr = 6;

    private const int Width = 45;
    private const int Height = 37;

    // A page's photometric interpretation, and the components of its JPEGs.
    private static readonly Dictionary<string, (int Photometric, (byte Id, int Horizontal, int Vertical)[] Components)> Kinds = new()
    {
        ["grey, white as 0"] = (White, [(1, 1, 1)]),
        ["grey"] = (Black, [(1, 1, 1)]),
        ["RGB"] = (Rgb, [(0, 1, 1), (1, 1, 1), (2, 1, 1)]),
        ["RGB with the ids of YCbCr"] = (Rgb, [(1, 1, 1), (2, 1, 1), (3, 1, 1)]),
        ["RGB with letters as ids"] = (Rgb, [((byte)'R', 1, 1), ((byte)'G', 1, 1), ((byte)'B', 1, 1)]),
        ["CMYK"] = (Cmyk, [(1, 1, 1), (2, 1, 1), (3, 1, 1), (4, 1, 1)]),
        ["YCbCr, 1 by 1"] = (YCbCr, [(1, 1, 1), (2, 1, 1), (3, 1, 1)]),
        ["YCbCr, 2 by 1"] = (YCbCr, [(1, 2, 1), (2, 1, 1), (3, 1, 1)]),
        ["YCbCr, 1 by 2"] = (YCbCr, [(1, 1, 2), (2, 1, 1), (3, 1, 1)]),
        ["YCbCr, 2 by 2"] = (YCbCr, [(1, 2, 2), (2, 1, 1), (3, 1, 1)]),
        ["YCbCr, 4 by 1"] = (YCbCr, [(1, 4, 1), (2, 1, 1), (3, 1, 1)]),
        ["YCbCr with letters as ids"] = (YCbCr, [((byte)'R', 1, 1), ((byte)'G', 1, 1), ((byte)'B', 1, 1)]),
    };

    // What the message of each file has after "The TIFF".
    private static readonly Dictionary<string, (Func<byte[]> File, string Refusal)> Refusals = new()
    {
        ["16 bits"] =
            (() => Page(Black).Field(258, 3, 16).Build(), " has 16 bits a channel in a JPEG, which the library doesn't read"),
        ["no depth"] = (() => Page(Black).Without(258).Build(), " has 1 bit a channel in a JPEG, which the library doesn't read"),
        ["a palette"] = (() => Page(Palette).Build(), " has a palette in a JPEG, which the library doesn't read"),
        ["YCbCr in planes"] =
            (() => Page(YCbCr, 3).Planes().Segments([], [], []).Build(),
                " has YCbCr in planes or with other channels, which the library doesn't read"),
        ["YCbCr with an alpha"] =
            (() => Page(YCbCr, 4).Extra(2).Build(),
                " has YCbCr in planes or with other channels, which the library doesn't read"),
        ["the order of fax"] =
            (() => Page(Black).Field(266, 3, 2).Build(),
                " has its bits in the order of fax (FillOrder 2), which the library doesn't read here"),
        ["a lossless strip"] =
            (() => Page(Black).Segments(Frame(marker: 0xC3)).Build(),
                "'s strip 1 can't be read. The JPEG is lossless (SOF3), which PDF can't hold"),
        ["an arithmetic-coded strip"] =
            (() => Page(Black).Segments(Frame(marker: 0xC9)).Build(),
                "'s strip 1 can't be read. The JPEG is arithmetic-coded (SOF9), which PDF can't hold"),
        ["a strip of 12 bits"] =
            (() => Page(Black).Segments(Frame(marker: 0xC1, precision: 12)).Build(),
                "'s strip 1 can't be read. The JPEG has 12 bits per sample, and PDF holds 8"),
        ["grey with an alpha"] =
            (() => Page(Black, 2).Extra(2).Segments(Frame(components: 2)).Build(),
                " has 2 channels in one JPEG, which the library doesn't read"),
        ["CMYK with an alpha"] =
            (() => Page(Cmyk, 5).Extra(2).Segments(Frame(components: 5)).Build(),
                " has 5 channels in one JPEG, which the library doesn't read"),
        ["a lossless tile"] =
            (() => Page(Black).Tiles(48, 48).Segments(Frame(marker: 0xC3)).Build(),
                "'s tile 1 can't be read. The JPEG is lossless (SOF3), which PDF can't hold"),
        ["a tile over the limit"] =
            (() => Page(Black).Tiles(65_520, 65_520).Segments(Frame(65_520, 65_520)).Build(),
                "'s tile 1 can't be read: it would take 4,292,870,400 bytes to decode and scale, more than the 268,435,456 the "
                + "library allows"),
    };

    // What the message of each file has after "The TIFF", with "strip", which is "tile" for the same page in tiles.
    private static readonly Dictionary<string, (Func<TestTiffBuilder, TestTiffBuilder> Change, string Problem)> Damages = new()
    {
        ["not a JPEG"] = (page => page.Segments([1, 2, 3, 4]), " is damaged: its strip 1 isn't a JPEG"),
        ["nothing"] = (page => page.Segments([[]]), " is damaged: its strip 1 isn't a JPEG"),
        ["a start alone"] = (page => page.Segments([0xFF, 0xD8]), " is damaged: its strip 1 isn't a JPEG"),
        ["a narrow JPEG"] = (page => page.Segments(Grey(47, 48)), " is damaged: its strip 1 is a JPEG of 47 by 48 pixels, not 48 by 48"),
        ["a wide JPEG"] = (page => page.Segments(Grey(49, 48)), " is damaged: its strip 1 is a JPEG of 49 by 48 pixels, not 48 by 48"),
        ["a low JPEG"] = (page => page.Segments(Grey(48, 47)), " is damaged: its strip 1 is a JPEG of 48 by 47 pixels, not 48 by 48"),
        ["a high JPEG"] = (page => page.Segments(Grey(48, 49)), " is damaged: its strip 1 is a JPEG of 48 by 49 pixels, not 48 by 48"),
        ["three channels for one"] =
            (page => page.Segments(new TestJpegEncoder(48, 48, (1, 1, 1), (2, 1, 1), (3, 1, 1)).Build()),
                " is damaged: its strip 1 is a JPEG of 3 channels, not 1"),
        ["no end"] =
            (page => page.Segments(Grey(48, 48)[..^2]), "'s strip 1 can't be read. The JPEG is damaged: it ends before its end marker"),
    };

    // JPEGTables that aren't a list of tables.
    private static readonly Dictionary<string, byte[]> WrongLists = new()
    {
        ["no start"] = [.. TestTiffJpegs.Tables(Grey(48, 48))[2..]],
        ["a start alone"] = [0xFF, 0xD8],
        ["an end alone"] = [0xFF, 0xD9],
        ["no end"] = TestTiffJpegs.Tables(Grey(48, 48))[..^2],
        ["an end cut in two"] = TestTiffJpegs.Tables(Grey(48, 48))[..^1],
        ["a byte between two markers"] = [0xFF, 0xD8, 0x00, 0xFF, 0xD9],
        ["a marker without a length"] = [0xFF, 0xD8, 0xFF, 0xDB, 0],
        ["a length under 2"] = [0xFF, 0xD8, 0xFF, 0xDB, 0, 1, 0xFF, 0xD9],
        ["a table past the end"] = [0xFF, 0xD8, 0xFF, 0xDB, 0, 5, 0xFF, 0xD9],
        ["a quantizer too few"] = OneTable(0xDB, new byte[64]),
        ["a quantizer of 16 bits too few"] = OneTable(0xDB, [0x10, .. new byte[127]]),
        ["a byte after the last table"] = OneTable(0xDB, new byte[66]),
        ["a fifth table of quantizers"] = OneTable(0xDB, [4, .. new byte[64]]),
        ["quantizers of 24 bits"] = OneTable(0xDB, [0x20, .. new byte[192]]),
        ["fifteen lengths of codes"] = OneTable(0xC4, new byte[16]),
        ["a symbol too few"] = OneTable(0xC4, [0, 0, 2, .. new byte[14], 1]),
        ["a fifth table of codes"] = OneTable(0xC4, [0x14, .. new byte[16]]),
        ["codes of a third kind"] = OneTable(0xC4, [0x20, .. new byte[16]]),
        ["257 symbols"] = OneTable(0xC4, [0, .. new byte[14], 2, 255, .. new byte[257]]),
        ["a frame"] = [0xFF, 0xD8, .. new TestJpegBuilder().Frame(48, 48, 1).Build()[2..], 0xFF, 0xD9],
        ["a whole JPEG"] = Grey(48, 48),
        ["a second start"] = [0xFF, 0xD8, 0xFF, 0xD8, 0xFF, 0xD9],
    };

    public static TheoryData<string> KindNames => [.. Kinds.Keys];

    public static TheoryData<string> RefusalNames => [.. Refusals.Keys];

    public static TheoryData<string> DamageNames => [.. Damages.Keys];

    public static TheoryData<string> WrongListNames => [.. WrongLists.Keys];

    // Each strip or tile is what the decoder gives for it alone, and the last strip may have as many rows as the others.
    [Theory]
    [MemberData(nameof(KindNames))]
    public void EachKindGivesItsPixels(string kind)
    {
        var (photometric, components) = Kinds[kind];
        (int Width, int Height, bool IsTiled, bool IsWhole)[] layouts =
            [(Width, Height, false, false), (Width, 16, false, false), (Width, 16, false, true), (32, 16, true, true)];
        foreach (var (width, height, isTiled, isWhole) in layouts)
        {
            foreach (var tables in new[] { "own", "shared", "both" })
            {
                foreach (var bigEndian in new[] { false, true })
                {
                    var expected = new byte[Width * Height * components.Length];
                    var segments = new List<byte[]>();
                    for (var top = 0; top < Height; top += height)
                    {
                        for (var left = 0; left < Width; left += width)
                        {
                            var jpeg = Strip(width, isWhole ? height : Math.Min(height, Height - top), segments.Count, components);
                            segments.Add(tables == "shared" ? TestTiffJpegs.WithoutTables(jpeg.Build()) : jpeg.Build());
                            var alone = JpegDecoderTests.Decoded(jpeg.Adobe((byte)(photometric == YCbCr ? 1 : 0)).Build());
                            TestTiffJpegs.Place(JpegDecoderTests.Rows(alone), width, expected, Width, left, top, components.Length);
                        }
                    }

                    var page = TestTiffJpegs.Page(Width, Height, photometric, components.Length, bigEndian).Segments([.. segments]);
                    page = isTiled ? page.Tiles(width, height) : page.Strips(height);
                    if (tables != "own")
                    {
                        // A strip's own tables count, and not the page's, which would give others here.
                        var shared = Strip(8, 8, 0, components);
                        shared = tables == "both" ? shared.Quantizer(0, 9) : shared;
                        page.Bytes(TestTiffJpegs.JpegTables, TestTiffJpegs.Tables(shared.Build()));
                    }

                    var (colour, mask) = TiffImage.Read(page.Build()).Decode();

                    Assert.Null(mask);
                    Assert.True(
                        expected.Select(sample => photometric == White ? (byte)(255 - sample) : sample).SequenceEqual(colour),
                        $"{kind} in parts of {width} by {height}, tables {tables}, big-endian {bigEndian}");
                }
            }
        }
    }

    [Fact]
    public void PlanesAndAlphasAreRead()
    {
        (byte, int, int)[] one = [(1, 1, 1)];
        (byte, int, int)[] four = [(0, 1, 1), (1, 1, 1), (2, 1, 1), (3, 1, 1)];
        byte[][] strips = [.. Enumerable.Range(0, 9).Select(number => Strip(Width, number % 3 == 2 ? 5 : 16, number, one).Build())];
        byte[][] planes = [.. Enumerable.Range(0, 3).Select(plane => Pixels(strips[(3 * plane)..(3 * (plane + 1))]))];
        var whole = Pixels([Strip(Width, Height, 0, four).Adobe(0).Build()]);
        TestTiffBuilder Four() => TestTiffJpegs.Page(Width, Height, Rgb, 4).Segments(Strip(Width, Height, 0, four).Build());

        var inPlanes = TiffImage.Read(TestTiffJpegs.Page(Width, Height, Rgb, 3).Planes().Strips(16).Segments(strips).Build());
        var masked = TiffImage.Read(Four().Extra(2).Build());
        var dropped = TiffImage.Read(Four().Extra(0).Build());

        Assert.Equal(Enumerable.Range(0, Width * Height).SelectMany(i => planes.Select(plane => plane[i])), inPlanes.Decode().Colour);
        Assert.Equal(whole.Where((_, i) => i % 4 != 3), masked.Decode().Colour);
        Assert.Equal(whole.Where((_, i) => i % 4 == 3), masked.Decode().Mask);
        Assert.Equal(whole.Where((_, i) => i % 4 != 3), dropped.Decode().Colour);
        Assert.Null(dropped.Decode().Mask);

        // As many channels as one JPEG can't have.
        foreach (var (photometric, colours) in new[] { (Black, 1), (Cmyk, 4) })
        {
            byte[][] channels = [.. Enumerable.Range(0, colours + 1).Select(number => Strip(Width, Height, number, one).Build())];
            var (colour, mask) = TiffImage.Read(
                TestTiffJpegs.Page(Width, Height, photometric, colours + 1).Planes().Extra(2).Segments(channels).Build()).Decode();

            byte[][] samples = [.. channels.Select(channel => Pixels([channel]))];
            Assert.Equal(Enumerable.Range(0, Width * Height).SelectMany(i => samples[..colours].Select(plane => plane[i])), colour);
            Assert.Equal(samples[colours], mask);
        }

        static byte[] Pixels(byte[][] jpegs) => [.. jpegs.SelectMany(jpeg => JpegDecoderTests.Rows(JpegDecoderTests.Decoded(jpeg)))];
    }

    [Theory]
    [InlineData("texture-jpeg.tif")]
    [InlineData("texture-jpeg-cmyk.tif")]
    [InlineData("YCbCr at 2 by 2, in strips")]
    [InlineData("YCbCr at 2 by 1, in tiles")]
    [InlineData("RGB, in strips")]
    [InlineData("grey, white as 0")]
    public void EachFileMatchesPillow(string name)
    {
        var file = name switch
        {
            "YCbCr at 2 by 2, in strips" => InParts(YCbCr, 45, 16, (2, 2)),
            "YCbCr at 2 by 1, in tiles" => InParts(YCbCr, 32, 32, (2, 1)),
            "RGB, in strips" => InParts(Rgb, 45, 16),
            "grey, white as 0" => InParts(White, 45, 16),
            _ => TestImages.Bytes(name),
        };
        var expected = Pillow.ReadPage(GeneratedFiles.SaveAs(file, $"-{string.Concat(name.Where(char.IsAsciiLetterOrDigit))}.tif"), 1);

        var image = TiffImage.Read(file);

        Assert.Equal((expected.Width, expected.Height), (image.PixelWidth, image.PixelHeight));
        Assert.Equal(expected.Mode, image.Layout.Channels switch { 1 => "L", 3 => "RGB", _ => "CMYK" });
        // As JpegPillowTests has it: the two readers round, and the conversion from luma and chroma adds the differences up.
        var differences = expected.Samples.Zip(image.Decode().Colour, (one, other) => Math.Abs(one - other)).ToList();
        Assert.Equal(expected.Samples.Length, image.Decode().Colour.Length);
        Assert.InRange(differences.Max(), 0, name.Contains("YCbCr", StringComparison.Ordinal) ? 5 : name == "texture-jpeg.tif" ? 3 : 1);
        Assert.InRange(differences.Average(), 0, 0.5);
    }

    // As Technical Note 2 asks: whatever a JPEG file's own markers would say.
    [Theory]
    [InlineData(White)]
    [InlineData(Black)]
    [InlineData(Rgb)]
    [InlineData(Cmyk)]
    [InlineData(YCbCr)]
    public void MarkersDontDecideTheColours(int photometric)
    {
        var channels = photometric switch { Cmyk => 4, Rgb or YCbCr => 3, _ => 1 };
        (byte, int, int)[] components = [.. Enumerable.Range(1, channels).Select(id => ((byte)id, 1, 1))];
        var tables = TestTiffJpegs.Tables(Strip(Width, Height, 0, components).Build());
        TiffImage Of(byte[] inStrip, byte[] inTables)
        {
            var strip = TestTiffJpegs.WithoutTables(Strip(Width, Height, 0, components).Prefix(inStrip).Build());
            return TiffImage.Read(TestTiffJpegs.Page(Width, Height, photometric, channels).Segments(strip)
                .Bytes(TestTiffJpegs.JpegTables, [0xFF, 0xD8, .. inTables, .. tables[2..]]).Build());
        }

        var plain = Of([], []);
        Dictionary<string, TestJpegBuilder> markers = new()
        {
            ["JFIF"] = new TestJpegBuilder().Jfif(1, 200, 200),
            ["Adobe, 0"] = new TestJpegBuilder().Adobe(0),
            ["Adobe, 1"] = new TestJpegBuilder().Adobe(1),
            ["Adobe, 2"] = new TestJpegBuilder().Adobe(2),
            ["Exif"] = new TestJpegBuilder().Exif(6, (200, 1), (200, 1), 2),
            ["a comment"] = new TestJpegBuilder().Comment("RGB"),
        };
        foreach (var (name, builder) in markers)
        {
            var marker = builder.Build()[2..];
            foreach (var image in new[] { Of(marker, []), Of([], marker) })
            {
                Assert.True(plain.Decode().Colour.SequenceEqual(image.Decode().Colour), name);
                Assert.True(plain.AsItIs(null).Colours.Data.Span.SequenceEqual(image.AsItIs(null).Colours.Data.Span), name);
                Assert.Equal((1, 96d, 96d), (image.Orientation, image.HorizontalResolution, image.VerticalResolution));
            }
        }
    }

    [Theory]
    [MemberData(nameof(RefusalNames))]
    public void EachRefusalNamesItsKind(string name)
    {
        var (file, refusal) = Refusals[name];

        Assert.Equal($"The TIFF{refusal}.", Assert.Throws<NotSupportedException>(() => TiffImage.Read(file())).Message);
    }

    [Theory]
    [MemberData(nameof(DamageNames))]
    public void EachDamageHasItsMessage(string name)
    {
        var (change, problem) = Damages[name];

        string Message(TestTiffBuilder page) => Assert.Throws<InvalidDataException>(() => TiffImage.Read(change(page).Build())).Message;

        Assert.Equal($"The TIFF{problem}.", Message(TestTiffJpegs.Page(48, 48, Black, 1)));
        Assert.Equal(
            $"The TIFF{problem.Replace("strip", "tile", StringComparison.Ordinal)}.",
            Message(TestTiffJpegs.Page(48, 48, Black, 1).Tiles(48, 48)));
    }

    // Data that goes into the PDF as it is isn't looked at (TF-05). This page's can't: its strip or tile goes on below it.
    [Theory]
    [InlineData("a wrong code", "scan 1 has a wrong Huffman code in MCU 1")]
    [InlineData("no tables", "scan 1 needs a table that isn't defined")]
    public void DamagedDataIsFoundWhereItIsDecoded(string kind, string problem)
    {
        var jpeg = kind == "no tables"
            ? TestTiffJpegs.WithoutTables(Grey(48, 48))
            : JpegDamageTests.WithScanData(Grey(48, 48), "1111 0000 0000 0000 0000 0000");
        string Message(TestTiffBuilder page) =>
            Assert.Throws<InvalidDataException>(() => TiffImage.Read(page.Segments(jpeg).Build())).Message;

        Assert.Equal(
            $"The TIFF's strip 1 can't be read. The JPEG is damaged: {problem}.",
            Message(TestTiffJpegs.Page(48, 47, Black, 1).Strips(48)));
        Assert.Equal(
            $"The TIFF's tile 1 can't be read. The JPEG is damaged: {problem}.",
            Message(TestTiffJpegs.Page(48, 47, Black, 1).Tiles(48, 48)));
    }

    // The rows that the page needs of a strip are given, and it may have as many as its field says.
    [Theory]
    [InlineData(32, 4, "20 by 4 pixels, not 20 by 5")]
    [InlineData(32, 5, null)]
    [InlineData(32, 32, null)]
    [InlineData(32, 33, "20 by 33 pixels, not 20 by 5")]
    [InlineData(uint.MaxValue, 36, "20 by 36 pixels, not 20 by 37")]
    [InlineData(uint.MaxValue, 40, null)]
    public void AStripHasTheRowsThatThePageNeeds(long rowsPerStrip, int rows, string? problem)
    {
        var isOne = rowsPerStrip > Height;
        byte[][] strips = isOne ? [Grey(20, rows)] : [Grey(20, 32), Grey(20, rows)];
        var file = TestTiffJpegs.Page(20, Height, Black, 1).Field(278, 4, rowsPerStrip).Segments(strips).Build();

        var error = Record.Exception(() => TiffImage.Read(file));

        Assert.Equal(problem is null ? null : $"The TIFF is damaged: its strip {(isOne ? 1 : 2)} is a JPEG of {problem}.", error?.Message);
    }

    [Theory]
    [MemberData(nameof(WrongListNames))]
    public void AWrongListOfTablesIsDamage(string name)
    {
        var file = TestTiffJpegs.Page(48, 48, Black, 1).Segments(Grey(48, 48)).Bytes(TestTiffJpegs.JpegTables, WrongLists[name]).Build();

        Assert.Equal(
            "The TIFF is damaged: its JPEGTables hold no list of tables.",
            Assert.Throws<InvalidDataException>(() => TiffImage.Read(file)).Message);
    }

    [Fact]
    public void AListOfTablesPastTheEndIsDamage()
    {
        var file = TiffPageTests.WithCount(
            TestTiffJpegs.Page(48, 48, Black, 1).Segments(Grey(48, 48)).Bytes(TestTiffJpegs.JpegTables, new byte[8]).Build(),
            TestTiffJpegs.JpegTables,
            1_000_000);

        Assert.Equal(
            "The TIFF is damaged: its JPEGTables runs past the end of the file.",
            Assert.Throws<InvalidDataException>(() => TiffImage.Read(file)).Message);
    }

    // A later table takes the place of an earlier one with its number (T.81, B.2.4). Four of 64 quantizers of 16 bits and eight of
    // 256 symbols, each in a segment of its own, are the most: 2,748 bytes, which are read again for each strip or tile.
    [Fact]
    public void OnlyTheLastOfEachTableCounts()
    {
        const int Most = (4 * (4 + 1 + 128)) + (8 * (4 + 17 + 256));
        byte[][] quantizers = [.. Enumerable.Range(0, 4).Select(n => (byte[])[(byte)(0x10 + n), .. Enumerable.Repeat((byte)2, 128)])];
        byte[][] codes =
        [
            .. Enumerable.Range(0, 8).Select(n => (byte[])
                [(byte)((n / 4 * 0x10) + (n % 4)), .. new byte[14], 1, 255, .. Enumerable.Range(0, 256).Select(i => (byte)i)]),
        ];
        byte[] apart =
        [
            .. quantizers.SelectMany(table => new TestJpegBuilder().Segment(0xDB, table).Build()[2..]),
            .. codes.SelectMany(table => new TestJpegBuilder().Segment(0xC4, table).Build()[2..]),
        ];
        var together = new TestJpegBuilder().Segment(0xDB, [.. quantizers.SelectMany(table => table)])
            .Segment(0xC4, [.. codes.SelectMany(table => table)]).Build()[2..];
        byte[] metadata = [.. new TestJpegBuilder().Comment(new string('x', 100)).Segment(0xDD, [0, 1]).Build()[2..], 0xFF, 0xFF];
        var used = TestTiffJpegs.Tables(Grey(48, 48))[2..^2];
        var strip = TestTiffJpegs.WithoutTables(Grey(48, 48));

        byte[] File(byte[] tables) => TestTiffJpegs.Page(48, 48, Black, 1).Segments(strip)
            .Bytes(TestTiffJpegs.JpegTables, [0xFF, 0xD8, .. tables, 0xFF, 0xD9]).Build();
        byte[] Read(byte[] file) => TiffPage.Read(file, TiffPages.Read(file)[0]).JpegTables.ToArray();
        byte[] Often(byte[] tables) => [.. Enumerable.Repeat((byte[])[.. tables, .. metadata], 20).SelectMany(bytes => bytes)];

        Assert.Equal(Most, apart.Length);
        Assert.All([apart, together, used], tables => Assert.Equal(tables, Read(File([.. tables, .. metadata]))));
        Assert.All([Often(apart), Often(together), [.. used, .. together]], tables => Assert.Equal(apart, Sorted(Read(File(tables)))));

        var file = File([.. Often(together), .. used]);
        Assert.InRange(Read(file).Length, used.Length, Most);
        Assert.Equal(JpegDecoderTests.Rows(JpegDecoderTests.Decoded(Grey(48, 48))), TiffImage.Read(file).Decode().Colour);
    }

    [Fact]
    public void AStripCutAnywhereIsDamage()
    {
        (byte, int, int)[] components = [(1, 2, 2), (2, 1, 1), (3, 1, 1)];
        byte[][] strips = [.. Enumerable.Range(0, 2).Select(number => Strip(20, 16, number, components).Build())];
        for (var length = 0; length < strips[1].Length; length++)
        {
            var file = TestTiffJpegs.Page(20, 32, YCbCr, 3).Strips(16).Segments(strips[0], strips[1][..length]).Build();

            var message = Assert.Throws<InvalidDataException>(() => TiffImage.Read(file)).Message;

            Assert.True(
                message == "The TIFF is damaged: its strip 2 isn't a JPEG."
                || message.StartsWith("The TIFF's strip 2 can't be read. The JPEG is damaged: ", StringComparison.Ordinal),
                $"{length} bytes: {message}");
        }
    }

    // Some programs write the field with every compression.
    [Fact]
    public void APredictorMeansNothing()
    {
        TestTiffBuilder Of() => TestTiffJpegs.Page(48, 48, Black, 1).Segments(Grey(48, 48));

        Assert.Equal(TiffImage.Read(Of().Build()).Decode().Colour, TiffImage.Read(Of().Field(317, 3, 2).Build()).Decode().Colour);
    }

    [Fact]
    public void ThePagesTablesCanBeOfEitherTypeOfBytes()
    {
        var tables = TestTiffJpegs.Tables(Grey(48, 48));
        var strip = TestTiffJpegs.WithoutTables(Grey(48, 48));
        TestTiffBuilder Of(int type) => TestTiffJpegs.Page(48, 48, Black, 1).Segments(strip).Bytes(TestTiffJpegs.JpegTables, tables, type);

        Assert.Equal(TiffImage.Read(Of(7).Build()).Decode().Colour, TiffImage.Read(Of(1).Build()).Decode().Colour);
    }

    private static TestTiffBuilder Page(int photometric, int channels = 1) => TestTiffJpegs.Page(Width, Height, photometric, channels);

    private static byte[] Grey(int width, int height) => new TestJpegEncoder(width, height, (1, 1, 1)).Build();

    // A JPEG up to its scan, whose data is no picture's.
    private static byte[] Frame(int width = Width, int height = Height, int components = 1, byte marker = 0xC0, byte precision = 8) =>
        new TestJpegBuilder().Tables().Frame(width, height, components, marker, precision).Scan(1, 2, 3).End().Build();

    // A strip or tile whose blocks are of colours that go with its number.
    private static TestJpegEncoder Strip(int width, int height, int number, (byte Id, int Horizontal, int Vertical)[] components)
    {
        var encoder = new TestJpegEncoder(width, height, components);
        for (var component = 0; component < components.Length; component++)
        {
            for (var block = 0; block < encoder.BlockCount(component); block++)
            {
                encoder.Block(component, block)[0] = (short)((((37 * number) + (59 * component) + (11 * block)) % 80) - 40);
            }
        }

        return encoder;
    }

    private static byte[] InParts(int photometric, int width, int height, (int, int) lumaFactors = default) => TestTiffJpegs.InParts(
        Width, Height, photometric, photometric is Rgb or YCbCr ? 3 : 1, width, height,
        (x, y, channel) => 80 + (2 * x) - y + (channel * (x + y) / 4), lumaFactors).Build();

    private static byte[] OneTable(byte marker, byte[] table) => [.. new TestJpegBuilder().Segment(marker, table).Build(), 0xFF, 0xD9];

    // The segments of a list of tables by their marker, quantizers first, and by the number of the one table in each.
    private static byte[] Sorted(byte[] list)
    {
        var segments = new List<byte[]>();
        for (var at = 0; at < list.Length; at += segments[^1].Length)
        {
            segments.Add(list[at..(at + 2 + BinaryPrimitives.ReadUInt16BigEndian(list.AsSpan(at + 2)))]);
        }

        return [.. segments.OrderByDescending(segment => segment[1]).ThenBy(segment => segment[4]).SelectMany(segment => segment)];
    }
}
