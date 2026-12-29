using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// What a TIFF page's directory says (P4 image formats spec, TF-01 to TF-03): its fields, their defaults, what is refused and
/// what is damaged. No page's data is decoded here.
/// </summary>
public sealed class TiffPageTests
{
    private const int Width = 256;
    private const int Height = 257;
    private const int BitsPerSample = 258;
    private const int Compression = 259;
    private const int Photometric = 262;
    private const int FillOrder = 266;
    private const int StripOffsets = 273;
    private const int Orientation = 274;
    private const int SamplesPerPixel = 277;
    private const int RowsPerStrip = 278;
    private const int StripByteCounts = 279;
    private const int XResolution = 282;
    private const int YResolution = 283;
    private const int Planar = 284;
    private const int T4Options = 292;
    private const int ResolutionUnit = 296;
    private const int Predictor = 317;
    private const int ColorMap = 320;
    private const int TileWidth = 322;
    private const int TileLength = 323;
    private const int TileOffsets = 324;
    private const int TileByteCounts = 325;
    private const int SampleFormat = 339;
    private const int IccTag = 34_675;

    private const int Byte = 1;
    private const int Short = 3;
    private const int Long = 4;
    private const int Rational = 5;

    // What each file has, between "The TIFF " and the full stop.
    private static readonly Dictionary<string, (byte[] File, string Refusal)> Refusals = new()
    {
        ["fax of 8 bits"] =
            (Grey().Field(Compression, Short, 2).Build(), "has fax data with 1 channel of 8 bits, which the library doesn't read"),
        ["fax of 2 channels"] =
            (new TestTiffBuilder().Page(1, 1, 1, 0, 1, 1).Field(Compression, Short, 3).Build(),
                "has fax data with 2 channels of 1 bit, which the library doesn't read"),
        ["fax in RGB"] =
            (Rgb().Field(Compression, Short, 4).Build(), "has fax data with 3 channels of 8 bits, which the library doesn't read"),
        ["compression 7"] = (Grey().Field(Compression, Short, 7).Build(), "has compression 7, which the library doesn't read"),
        ["compression 50000"] = (Grey().Field(Compression, Short, 50_000).Build(), "has compression 50000, which the library doesn't read"),
        ["the old JPEG"] =
            (Grey().Field(Compression, Short, 6).Build(), "is compressed as an old-style JPEG (compression 6), which the library doesn't read"),
        ["a mask"] = (Grey().Field(Photometric, Short, 4).Build(), "has photometric interpretation 4, which the library doesn't read"),
        ["YCbCr"] =
            (Rgb().Field(Photometric, Short, 6).Build(), "has photometric interpretation 6 (YCbCr), which the library reads only as a JPEG"),
        ["Lab"] = (Rgb().Field(Photometric, Short, 8).Build(), "has photometric interpretation 8 (Lab), which the library doesn't read"),
        ["LogLuv"] =
            (Rgb().Field(Photometric, Short, 32_845).Build(), "has photometric interpretation 32845, which the library doesn't read"),
        ["12 bits"] =
            (Grey().Field(BitsPerSample, Short, 12).Build(),
                "has 12 bits a channel with photometric interpretation 1, which the library doesn't read"),
        ["32 bits"] =
            (Grey().Field(BitsPerSample, Short, 32).Build(),
                "has 32 bits a channel with photometric interpretation 1, which the library doesn't read"),
        ["RGB at 4 bits"] =
            (Rgb().Field(BitsPerSample, Short, 4, 4, 4).Build(),
                "has 4 bits a channel with photometric interpretation 2, which the library doesn't read"),
        ["CMYK without a depth"] =
            (Page(5, 1, 2, 3, 4).Without(BitsPerSample).Build(),
                "has 1 bit a channel with photometric interpretation 5, which the library doesn't read"),
        ["a palette at 16 bits"] =
            (Palette().Field(BitsPerSample, Short, 16).Build(),
                "has 16 bits a channel with photometric interpretation 3, which the library doesn't read"),
        ["5, 6 and 5 bits"] =
            (Rgb().Field(BitsPerSample, Short, 5, 6, 5).Build(), "has channels of different depths, which the library doesn't read"),
        ["signed samples"] =
            (Grey().Field(SampleFormat, Short, 2).Build(),
                "has samples of format 2, not unsigned integers, which the library doesn't read"),
        ["floating-point samples"] =
            (Rgb().Field(SampleFormat, Short, 1, 1, 3).Build(),
                "has samples of format 3, not unsigned integers, which the library doesn't read"),
        ["other inks"] = (Page(5, 1, 2, 3, 4).Field(332, Short, 2).Build(), "has inks other than CMYK, which the library doesn't read"),
        ["the order of fax"] =
            (Grey().Field(266, Short, 2).Build(), "has its bits in the order of fax (FillOrder 2), which the library doesn't read here"),
        ["predictor 3"] =
            (Grey().Compression(5).Field(Predictor, Short, 3).Build(), "has predictor 3 at 8 bits, which the library doesn't read"),
        ["predictor 2 at 4 bits"] =
            (new TestTiffBuilder().Page(2, 1, 4, 1, 1, 2).Compression(8).Field(Predictor, Short, 2).Build(),
                "has predictor 2 at 4 bits, which the library doesn't read"),
        ["a palette multiplied by an alpha"] =
            (Page(3, 1, 255).Extra(1).Field(ColorMap, Short, new long[768]).Build(),
                "has a palette whose colours are multiplied by an alpha, which the library doesn't read"),
        ["a side of 2^31"] = (Grey().Field(Width, Long, 1L << 31).Build(), "is 2147483648 by 1 pixels, more than the library reads"),
        ["another side of 2^32"] = (Grey().Field(Height, Long, uint.MaxValue).Build(), "is 1 by 4294967295 pixels, more than the library reads"),
    };

    // What is wrong with each file, after "The TIFF is damaged: ".
    private static readonly Dictionary<string, (byte[] File, string Problem)> Damages = new()
    {
        ["no width"] = (Grey().Without(Width).Build(), "it has no ImageWidth"),
        ["no height"] = (Grey().Without(Height).Build(), "it has no ImageLength"),
        ["a width without a value"] = (Grey().Field(Width, Short).Build(), "it has no ImageWidth"),
        ["no photometric"] = (Grey().Without(Photometric).Build(), "it has no PhotometricInterpretation"),
        ["no offsets"] = (Grey().Without(StripOffsets).Build(), "it has no StripOffsets"),
        ["no byte counts"] = (Grey().Compression(5).Without(StripByteCounts).Build(), "it has no StripByteCounts"),
        ["no tile length"] = (Tile().Without(TileLength).Build(), "it has no TileLength"),
        ["no tile offsets"] = (Tile().Without(TileOffsets).Build(), "it has no TileOffsets"),
        ["no tile byte counts"] = (Tile().Compression(8).Without(TileByteCounts).Build(), "it has no TileByteCounts"),
        ["no palette"] = (Palette().Without(ColorMap).Build(), "it has no ColorMap"),
        ["a width in text"] = (Grey().Field(Width, 2, 49, 0).Build(), "its ImageWidth has type 2"),
        ["a width as a fraction"] = (Grey().Field(Width, Rational, 1, 1).Build(), "its ImageWidth has type 5"),
        ["a height of type 0"] = (Grey().Field(Height, 0, 1).Build(), "its ImageLength has type 0"),
        ["offsets of 4 GiB"] = (WithCount(Grey().Build(), StripOffsets, uint.MaxValue), "its StripOffsets runs past the end of the file"),
        ["a palette past the end"] = (WithCount(Palette().Build(), ColorMap, 10_000), "its ColorMap runs past the end of the file"),
        ["a width of 0"] = (Grey().Field(Width, Short, 0).Build(), "its image is 0 by 1 pixels"),
        ["a height of 0"] = (Grey().Field(Height, Short, 0).Build(), "its image is 1 by 0 pixels"),
        ["tiles without a width"] = (Tile().Field(TileWidth, Short, 0).Build(), "its tiles are 0 by 16 pixels"),
        ["tiles without a height"] = (Tile().Field(TileLength, Short, 0).Build(), "its tiles are 16 by 0 pixels"),
        ["strips without rows"] = (Grey().Field(RowsPerStrip, Short, 0).Build(), "its strips have no rows"),
        ["no channel"] = (Grey().Field(SamplesPerPixel, Short, 0).Build(), "it has 0 channels, and its colours need 1"),
        ["RGB in one channel"] = (Grey().Field(Photometric, Short, 2).Build(), "it has 1 channel, and its colours need 3"),
        ["CMYK in three"] = (Rgb().Field(Photometric, Short, 5).Build(), "it has 3 channels, and its colours need 4"),
        ["2 depths for 3 channels"] = (Rgb().Field(BitsPerSample, Short, 8, 8).Build(), "it has 2 depths for 3 channels"),
        ["a short palette"] = (Palette().Field(ColorMap, Short, new long[767]).Build(), "its palette has 767 values, not 768"),
        ["a strip too few"] = (Grey(3).Strips(1).Field(StripOffsets, Long, 8, 8).Build(), "it has 2 of its 3 strips"),
        ["a byte count too few"] = (Grey(3).Strips(1).Field(StripByteCounts, Long, 1, 1).Build(), "it has 2 of its 3 strips"),
        ["a tile too few"] = (Tile(17).Field(TileOffsets, Long, 8).Build(), "it has 1 of its 2 tiles"),
        ["a plane too few"] = (Rgb().Planes().Field(StripOffsets, Long, 8, 8).Build(), "it has 2 of its 3 strips"),
        ["the same strip twice"] = (Repeated().Build(), "its strips hold more bytes than the file"),
        ["the same compressed strip twice"] =
            (Repeated().Compression(5).Build(), "its strips hold more bytes than the file"),
        ["a strip past the end"] =
            (Grey(3).Strips(1).Field(StripOffsets, Long, 8, 1_000_000, 8).Build(), "its strip 2 runs past the end of the file"),
        ["a strip at 4 GiB"] = (Grey().Field(StripOffsets, Long, uint.MaxValue).Build(), "its strip 1 runs past the end of the file"),
        ["a compressed strip past the end"] =
            (Grey().Compression(5).Field(StripByteCounts, Long, 1_000_000).Build(), "its strip 1 runs past the end of the file"),
        ["a tile past the end"] = (Tile(17).Field(TileOffsets, Long, 8, 1_000_000).Build(), "its tile 2 runs past the end of the file"),
        ["a strip a byte short"] = (Grey(3).Field(StripByteCounts, Long, 2).Build(), "its strip 1 ends before its last pixel"),
        ["a tile a byte short"] = (Tile().Field(TileByteCounts, Long, 15).Build(), "its tile 1 ends before its last pixel"),
    };

    public static TheoryData<string> RefusalNames => [.. Refusals.Keys];

    public static TheoryData<string> DamageNames => [.. Damages.Keys];

    [Theory]
    [InlineData(false, Short)]
    [InlineData(true, Short)]
    [InlineData(false, Long)]
    [InlineData(true, Long)]
    public void EachFieldIsRead(bool bigEndian, int type)
    {
        var file = new TestTiffBuilder(bigEndian).Page(40, 20, 16, 2, new int[40 * 20 * 5]).Extra(0, 2)
            .Compression(5, predictor: true).Planes().Tiles(32, 16)
            .Field(Width, type, 40).Field(Height, type, 20).Field(BitsPerSample, type, 16, 16, 16, 16, 16).Field(Compression, type, 5)
            .Field(Photometric, type, 2).Field(SamplesPerPixel, type, 5).Field(Planar, type, 2).Field(Predictor, type, 2)
            .Field(TileWidth, type, 32).Field(TileLength, type, 16).Field(338, type, 0, 2).Field(Orientation, type, 6)
            .Build();

        var page = Read(file);

        Assert.Equal((40, 20, 16, 5, 3, 4), (page.Width, page.Height, page.Bits, page.Channels, page.ColourChannels, page.AlphaChannel));
        Assert.Equal((TiffColours.Rgb, 5, 32, 16, 6), (page.Colours, page.Compression, page.SegmentWidth, page.SegmentHeight, page.Orientation));
        Assert.Equal((false, true, true, true, bigEndian), (page.IsAssociated, page.HasPredictor, page.InPlanes, page.IsTiled, page.BigEndian));
        Assert.Equal((2, 2, 64), (page.SegmentsAcross, page.SegmentsDown, page.SegmentRowBytes));
        Assert.Equal(20, page.Segments.Count);
        Assert.Equal(8, page.Segments[0].Start);
        Assert.All(page.Segments, segment => Assert.InRange(segment.Length, 1, 100));
        Assert.Equal(new SampleLayout(40, 20, 3, 16, 16, default), page.Layout);
    }

    [Fact]
    public void MissingFieldsHaveTheirDefaults()
    {
        var file = new TestTiffBuilder().Page(9, 3, 1, 0, new int[27])
            .Without(BitsPerSample).Without(Compression).Without(SamplesPerPixel).Without(RowsPerStrip).Without(StripByteCounts)
            .Build();

        var page = Read(file);

        Assert.Equal((1, 1, 1, -1, 1), (page.Bits, page.Channels, page.ColourChannels, page.AlphaChannel, page.Compression));
        Assert.Equal((9, 3, 2, 1), (page.SegmentWidth, page.SegmentHeight, page.SegmentRowBytes, page.Orientation));
        Assert.Equal((false, false, false, false), (page.IsAssociated, page.HasPredictor, page.InPlanes, page.IsTiled));
        Assert.Equal([(8, 6)], page.Segments);
        Assert.Equal((96d, 96d), (page.HorizontalResolution, page.VerticalResolution));
        Assert.Null(page.Profile);
        Assert.Null(page.IgnoredProfileReason);
        Assert.Equal(new SampleLayout(9, 3, 1, 1, 0, default), page.Layout);
    }

    // As a design program writes them: fields of its own, and others that TIFF 6.0 doesn't know or this page doesn't need.
    [Fact]
    public void UnknownFieldsAreIgnored()
    {
        var file = Grey(3).Unsorted()
            .Field(34_377, 7, new long[500]).Field(330, 13, 8).Field(700, 200, 1, 2, 3, 4, 5).Field(65_000, 0, 1)
            .Field(Predictor, Short, 3).Field(Planar, Short, 2).Field(ColorMap, 2, 1).Field(255, Short, 1)
            .Repeat(Width, Short, 77).Repeat(Compression, Short, 7)
            .Build();

        var page = Read(file);

        Assert.Equal((1, 3, 8, 1), (page.Width, page.Height, page.Bits, page.Compression));
        Assert.Equal((false, false), (page.HasPredictor, page.InPlanes));
        Assert.False(Read(Grey(3).Compression(32773).Field(Predictor, Short, 2).Build()).HasPredictor);
        Assert.Equal((1, 3), Size(Read(WithCount(Grey(3).Field(34_377, 7, new long[500]).Build(), 34_377, uint.MaxValue))));
    }

    [Fact]
    public void OneDepthStandsForEveryChannel()
    {
        var page = Read(Rgb().Field(BitsPerSample, Short, 8).Field(SampleFormat, Short, 1).Build());

        Assert.Equal((8, 3), (page.Bits, page.Channels));
    }

    // TIFF 6.0, section 19: a writer says "undefined" of samples that it only copies, and a reader takes them as numbers.
    [Fact]
    public void UndefinedSamplesAreNumbers()
    {
        Assert.Equal((8, 1), Kind(Grey().Field(SampleFormat, Short, 4)));
        Assert.Equal((8, 3), Kind(Rgb().Field(SampleFormat, Short, 4, 4, 4)));
        Assert.Equal((8, 3), Kind(Rgb().Field(SampleFormat, Short, 1, 4, 1)));
        Assert.Throws<NotSupportedException>(() => Kind(Rgb().Field(SampleFormat, Short, 4, 4, 2)));
        Assert.Throws<NotSupportedException>(() => Kind(Grey().Field(SampleFormat, Short, 5)));

        static (int Bits, int Channels) Kind(TestTiffBuilder file) => Read(file.Build()) is var page ? (page.Bits, page.Channels) : default;
    }

    [Fact]
    public void TilesMayUseTheStripsFields()
    {
        var tiles = new long[] { 8, 264 };
        var file = Tile(17).Without(TileOffsets).Without(TileByteCounts)
            .Field(StripOffsets, Long, tiles).Field(StripByteCounts, Long, 256, 256).Build();

        var page = Read(file);

        Assert.True(page.IsTiled);
        Assert.Equal([(8, 256), (264, 16)], page.Segments);
        Assert.Equal((17, 1), (page.Height, page.Width));
    }

    // Uncompressed data is as long as its rows need, so nothing is lost where a file doesn't say so.
    [Fact]
    public void AnUncompressedStripNeedsNoByteCount()
    {
        TestTiffBuilder[] files =
        [
            Grey(3).Strips(2).Without(StripByteCounts),
            Grey(3).Strips(2).Field(StripByteCounts, Long, 0, 0),
            Grey(3).Strips(2).Field(StripByteCounts, Long, 9, 900),
        ];
        foreach (var file in files.Select(file => file.Build()))
        {
            Assert.Equal([(8, 2), (10, 1)], Read(file).Segments);
        }
    }

    [Theory]
    [InlineData(2, 0, 1)]
    [InlineData(3, 0, 1)]
    [InlineData(3, 1, 2)]
    [InlineData(3, 4, 1)]
    [InlineData(3, 7, 2)]
    [InlineData(4, 1, 2)]
    public void AFaxPagesFieldsAreRead(int compression, int options, int fillOrder)
    {
        var file = new TestTiffBuilder().Page(9, 3, 1, 0).Segments([1, 2, 3])
            .Field(Compression, Short, compression).Field(T4Options, Long, options).Field(FillOrder, Short, fillOrder)
            .Field(Predictor, Short, 2);

        var page = Read(file.Build());

        Assert.True(page.IsFax);
        Assert.Equal((compression, false), (page.Compression, page.HasPredictor));
        Assert.Equal((compression == 3 && options % 2 == 1, fillOrder == 2), (page.IsTwoDimensional, page.HasTurnedBits));
        Assert.Equal(new SampleLayout(9, 3, 1, 1, 0, default), page.Layout);
        Assert.False(Read(Grey().Build()).IsFax);
    }

    // One real file says 0. Its strip goes on to the end of the file, and its rows say where its data ends.
    [Fact]
    public void AFaxPageInOneStripNeedsNoByteCount()
    {
        TestTiffBuilder Fax(int rows = 3) => new TestTiffBuilder().Page(9, 3, 1, 0).Strips(rows).Compression(4)
            .Segments([.. Enumerable.Repeat<byte[]>([1, 2, 3], 3 / rows)]);
        foreach (var file in new[] { Fax().Without(StripByteCounts).Build(), Fax().Field(StripByteCounts, Long, 0).Build() })
        {
            Assert.Equal([(8, file.Length - 8)], Read(file).Segments);
        }

        Assert.Equal([(8, 0), (12, 0), (16, 0)], Read(Fax(1).Field(StripByteCounts, Long, 0, 0, 0).Build()).Segments);
        Assert.Equal(
            "The TIFF is damaged: it has no StripByteCounts.",
            Assert.Throws<InvalidDataException>(() => Read(Fax(1).Without(StripByteCounts).Build())).Message);
        var past = Fax().Without(StripByteCounts).Field(StripOffsets, Long, 9_999).Build();
        Assert.Equal(
            "The TIFF is damaged: its strip 1 runs past the end of the file.",
            Assert.Throws<InvalidDataException>(() => Read(past)).Message);
    }

    [Theory]
    [MemberData(nameof(RefusalNames))]
    public void EachRefusalNamesItsKind(string kind)
    {
        var (file, refusal) = Refusals[kind];

        Assert.Equal($"The TIFF {refusal}.", Assert.Throws<NotSupportedException>(() => Read(file)).Message);
    }

    [Theory]
    [MemberData(nameof(DamageNames))]
    public void EachDamageHasItsMessage(string damage)
    {
        var (file, problem) = Damages[damage];

        Assert.Equal($"The TIFF is damaged: {problem}.", Assert.Throws<InvalidDataException>(() => Read(file)).Message);
    }

    // 204 by 98 is a fax's. Unit 1 gives an aspect ratio alone.
    [Theory]
    [InlineData(300, 1, 300, 1, 2, 300, 300)]
    [InlineData(300, 1, 300, 1, null, 300, 300)]
    [InlineData(204, 1, 98, 1, 2, 204, 98)]
    [InlineData(1181, 10, 1181, 10, 3, 299.974, 299.974)]
    [InlineData(2, 1, 1, 1, 1, 96, 96)]
    [InlineData(300, 1, 300, 1, 4, 96, 96)]
    [InlineData(300, 0, 300, 1, 2, 96, 96)]
    [InlineData(0, 1, 300, 1, 2, 96, 96)]
    [InlineData(300, 1, null, 1, 2, 96, 96)]
    public void TheResolutionIsRead(int x, int xOver, int? y, int yOver, int? unit, double horizontal, double vertical)
    {
        var builder = Grey().Field(XResolution, Rational, x, xOver);
        if (y is { } given)
        {
            builder.Field(YResolution, Rational, given, yOver);
        }

        if (unit is { } inches)
        {
            builder.Field(ResolutionUnit, Short, inches);
        }

        var page = Read(builder.Build());

        Assert.Equal(horizontal, page.HorizontalResolution, 1e-9);
        Assert.Equal(vertical, page.VerticalResolution, 1e-9);
    }

    // Nothing of the picture depends on these, so a wrong one is never damage.
    [Fact]
    public void AWrongResolutionOrTurnIsIgnored()
    {
        var file = Grey().Field(XResolution, Short, 300).Field(YResolution, Rational, 300, 1)
            .Field(ResolutionUnit, 2, 1).Field(Orientation, 2, 6).Build();
        var past = WithOffset(Grey().Field(XResolution, Rational, 300, 1).Field(YResolution, Rational, 300, 1).Build(), XResolution, uint.MaxValue);

        foreach (var page in new[] { Read(file), Read(past) })
        {
            Assert.Equal((96d, 96d, 1), (page.HorizontalResolution, page.VerticalResolution, page.Orientation));
        }

        for (var value = 0; value <= 9; value++)
        {
            Assert.Equal(value is 0 or 9 ? 1 : value, Read(Grey().Field(Orientation, Short, value).Build()).Orientation);
        }
    }

    [Fact]
    public void TheProfileIsRead()
    {
        (TestTiffBuilder Page, int Components, byte[] Profile, byte[] Other)[] kinds =
        [
            (Grey(), 1, TestProfiles.Grey, TestProfiles.DisplayP3V2),
            (Rgb(), 3, TestProfiles.DisplayP3V2, TestProfiles.Grey),
            (Palette(), 3, TestProfiles.DisplayP3V2, TestProfiles.Grey),
            (Page(5, 1, 2, 3, 4), 4, TestProfiles.Cmyk, TestProfiles.DisplayP3V2),
        ];
        foreach (var (builder, components, profile, other) in kinds)
        {
            var page = Read(builder.Bytes(IccTag, profile).Build());
            Assert.Equal(profile, page.Profile!.Bytes.ToArray());
            Assert.Null(page.IgnoredProfileReason);

            page = Read(builder.Bytes(IccTag, profile, Byte).Build());
            Assert.Equal(profile, page.Profile!.Bytes.ToArray());

            page = Read(builder.Bytes(IccTag, other).Build());
            _ = IccProfile.Check(other, components, out var reason);
            Assert.Null(page.Profile);
            Assert.NotNull(reason);
            Assert.Equal(reason, page.IgnoredProfileReason);

            var file = builder.Bytes(IccTag, profile).Build();
            foreach (var start in new[] { (uint)file.Length - 9, uint.MaxValue })
            {
                page = Read(WithOffset(file, IccTag, start));
                Assert.Null(page.Profile);
                Assert.Equal("the profile is damaged: it runs past the end of the file", page.IgnoredProfileReason);
            }
        }
    }

    // What is over the limit is refused before the data is looked for, which none of these files has: the ones at the limit
    // are damaged for that.
    [Fact]
    public void TheLimitIsWorkedOutFromTheFields()
    {
        TestTiffBuilder Empty(int width, int height, int bits, int photometric, int channels, params int[] extra) => new TestTiffBuilder()
            .Page(width, height, bits, photometric).Extra(extra).Field(SamplesPerPixel, Short, channels)
            .Field(BitsPerSample, Short, [.. Enumerable.Repeat((long)bits, channels)]);
        (Func<int, TestTiffBuilder> OfHeight, int Most, string Over)[] kinds =
        [
            (height => Empty(16_384, height, 8, 1, 1), 16_384, "268,451,840"),
            (height => Empty(8_192, height, 8, 2, 4, 2), 8_192, "268,468,224"), // RGB and its mask
            (height => Empty(16_384, height, 1, 1, 2, 2), 14_563, "268,443,648"), // black and white, and its mask at 8 bits
            (height => Empty(8_192, height, 8, 2, 4, 0), 8_192, "268,468,224"), // a channel that is dropped
            (height => Empty(1, height, 8, 1, 1).Tiles(16_384, 16), 16_384, "268,451,840"), // a tile's padding
            (height => Empty(int.MaxValue, height, 1, 1, 1), 1, "536,870,912"),
        ];
        foreach (var (ofHeight, most, over) in kinds)
        {
            var (at, past) = (ofHeight(most).Build(), ofHeight(most + 1).Build());
            _ = Assert.Throws<InvalidDataException>(() => Read(at)); // so that what follows allocates only its own
            var before = GC.GetAllocatedBytesForCurrentThread();

            Assert.Throws<InvalidDataException>(() => Read(at));
            var error = Assert.Throws<NotSupportedException>(() => Read(past));

            Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 1 << 16);
            Assert.Equal($"The TIFF takes {over} bytes decoded, more than the 268,435,456 the library decodes.", error.Message);
        }

        var most4 = Empty(int.MaxValue, int.MaxValue, 16, 5, 65_535).Field(BitsPerSample, Short, 16).Build();
        Assert.Throws<NotSupportedException>(() => Read(most4));
    }

    // The file's last byte may be a field's. The one after it doesn't exist.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(8)]
    public void AFieldMayEndWithTheFile(int past)
    {
        var palette = Palette().Build();
        byte[] resolution = [.. Grey().Field(XResolution, Rational, 1, 1).Field(YResolution, Rational, 300, 1).Build(), 44, 1, 0, 0, 1, 0, 0, 0];
        palette = WithOffset(palette, ColorMap, (uint)(palette.Length - (768 * 2) + past));
        resolution = WithOffset(resolution, XResolution, (uint)(resolution.Length - 8 + past));

        Assert.Equal(past == 0 ? 300d : 96d, Read(resolution).HorizontalResolution);
        if (past == 0)
        {
            Assert.Equal(768, Read(palette).Layout.Palette!.Length);
        }
        else
        {
            var damage = Assert.Throws<InvalidDataException>(() => Read(palette));
            Assert.Equal("The TIFF is damaged: its ColorMap runs past the end of the file.", damage.Message);
        }
    }

    // A pixel of 2^31 bits takes exactly the bytes of the limit, and has more channels than the reader counts.
    [Fact]
    public void ThereAreOnlySoManyChannels()
    {
        TestTiffBuilder Of(long channels) => new TestTiffBuilder().Page(1, 1, 1, 1).Field(SamplesPerPixel, Long, channels);

        var most = Assert.Throws<InvalidDataException>(() => Read(Of(int.MaxValue).Build()));
        var more = Assert.Throws<NotSupportedException>(() => Read(Of(1L << 31).Build()));

        Assert.Equal("The TIFF is damaged: its strip 1 runs past the end of the file.", most.Message);
        Assert.Equal("The TIFF has 2147483648 channels, more than the library reads.", more.Message);
    }

    // Each takes 24 bytes while the page is read, so that a file of nothing but their places could ask for 30 times its size.
    // None of these files has its data, so the ones that aren't too many are damaged for that.
    [Fact]
    public void ThereAreOnlySoManyStripsAndTiles()
    {
        const int Most = 11_184_810;
        TestTiffBuilder Of(int width, int height) => new TestTiffBuilder().Page(width, height, 1, 1);
        (TestTiffBuilder AtMost, string Problem, TestTiffBuilder More, string Refusal)[] kinds =
        [
            (Of(1, Most).Strips(1), "1 of its 11184810 strips", Of(1, Most + 1).Strips(1), "11184811 strips"),
            (Of(Most, 1).Tiles(1, 1), "1 of its 11184810 tiles", Of(Most + 1, 1).Tiles(1, 1), "11184811 tiles"),
            (Of(1, Most / 2).Strips(1).Planes().Field(SamplesPerPixel, Short, 2), "1 of its 11184810 strips",
                Of(1, (Most / 2) + 1).Strips(1).Planes().Field(SamplesPerPixel, Short, 2), "11184812 strips"),
        ];
        foreach (var (atMost, problem, more, refusal) in kinds)
        {
            var (at, past) = (atMost.Build(), more.Build());
            var before = GC.GetAllocatedBytesForCurrentThread();

            var damage = Assert.Throws<InvalidDataException>(() => Read(at));
            var error = Assert.Throws<NotSupportedException>(() => Read(past));

            Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 1 << 16);
            Assert.Equal($"The TIFF is damaged: it has {problem}.", damage.Message);
            Assert.Equal($"The TIFF has {refusal}, more than the library reads.", error.Message);
        }
    }

    private static (int Width, int Height) Size(TiffPage page) => (page.Width, page.Height);

    private static TiffPage Read(byte[] file) => TiffPage.Read(file, TiffPages.Read(file)[0]);

    // One pixel.
    private static TestTiffBuilder Page(int photometric, params int[] samples) => new TestTiffBuilder().Page(1, 1, 8, photometric, samples);

    private static TestTiffBuilder Grey(int height = 1) => new TestTiffBuilder().Page(1, height, 8, 1, new int[height]);

    private static TestTiffBuilder Rgb() => Page(2, 1, 2, 3);

    private static TestTiffBuilder Palette() => Page(3, 1).Field(ColorMap, Short, new long[768]);

    private static TestTiffBuilder Tile(int height = 1) => Grey(height).Tiles(16, 16);

    // Ten strips of 1,000 bytes, which are all the same ones.
    private static TestTiffBuilder Repeated() => new TestTiffBuilder().Page(100, 100, 8, 1).Segments(new byte[1_000]).Strips(10)
        .Field(StripOffsets, Long, [.. Enumerable.Repeat(8L, 10)]).Field(StripByteCounts, Long, [.. Enumerable.Repeat(1_000L, 10)]);

    // A field's number of values, and where they are, changed in the file.
    private static byte[] WithCount(byte[] file, int tag, uint count) => Changed(file, tag, 4, count);

    private static byte[] WithOffset(byte[] file, int tag, uint offset) => Changed(file, tag, 8, offset);

    private static byte[] Changed(byte[] file, int tag, int at, uint value)
    {
        var directory = BitConverter.ToInt32(file, 4);
        for (var entry = directory + 2; ; entry += 12)
        {
            if (BitConverter.ToUInt16(file, entry) == tag)
            {
                BitConverter.TryWriteBytes(file.AsSpan(entry + at), value);
                return file;
            }
        }
    }
}
