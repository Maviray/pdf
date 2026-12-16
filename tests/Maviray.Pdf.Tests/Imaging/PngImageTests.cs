using System.Buffers.Binary;
using System.IO.Compression;
using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

// The PNG reader (spec IM-02; P2.12 plan, Task 1).
public sealed class PngImageTests
{
    private const string Damaged = "The PNG is damaged: ";

    public static TheoryData<int, int, bool> Kinds()
    {
        var data = new TheoryData<int, int, bool>();
        foreach (var (type, depths) in new[] { (0, new[] { 1, 2, 4, 8, 16 }), (2, [8, 16]), (3, [1, 2, 4, 8]), (4, [8, 16]), (6, [8, 16]) })
        {
            foreach (var depth in depths)
            {
                data.Add(type, depth, false);
                data.Add(type, depth, true);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void ItReadsEveryColourTypeAndBitDepth(int type, int depth, bool interlaced)
    {
        var builder = new TestPngBuilder(9, 5, type, depth, interlaced);
        if (type == 3)
        {
            builder.Palette((255, 0, 0), (0, 255, 0));
        }

        var image = PngImage.Read(builder.Build());

        Assert.Equal((9, 5, 1), (image.PixelWidth, image.PixelHeight, image.Orientation));
        Assert.Equal((96d, 96d), (image.HorizontalResolution, image.VerticalResolution));
        Assert.Equal(new PngHeader(9, 5, depth, type, interlaced), image.Header);
        Assert.Equal(type is 4 or 6, image.HasSoftMask);
        Assert.Equal(type is 0 or 2 or 3 && !interlaced, image.PassesThrough);
        Assert.False(image.IsCmyk);
    }

    [Theory]
    [InlineData("type 2 at 4 bits", "its IHDR gives colour type 2 at bit depth 4, which PNG doesn't allow.")]
    [InlineData("type 3 at 16 bits", "its IHDR gives colour type 3 at bit depth 16, which PNG doesn't allow.")]
    [InlineData("type 1", "its IHDR gives colour type 1 at bit depth 8, which PNG doesn't allow.")]
    [InlineData("type 5", "its IHDR gives colour type 5 at bit depth 8, which PNG doesn't allow.")]
    [InlineData("type 7", "its IHDR gives colour type 7 at bit depth 8, which PNG doesn't allow.")]
    [InlineData("compression 1", "its IHDR gives a compression, filter or interlace method PNG doesn't define.")]
    [InlineData("filter 1", "its IHDR gives a compression, filter or interlace method PNG doesn't define.")]
    [InlineData("interlace 2", "its IHDR gives a compression, filter or interlace method PNG doesn't define.")]
    [InlineData("width 0", "its IHDR gives a width or height of 0, or more than 2,147,483,647.")]
    [InlineData("height 2^31", "its IHDR gives a width or height of 0, or more than 2,147,483,647.")]
    public void ItRefusesWhatPngDoesntAllow(string kind, string message)
    {
        var (type, depth) = kind switch
        {
            "type 2 at 4 bits" => (2, 4),
            "type 3 at 16 bits" => (3, 16),
            "type 1" => (1, 8),
            "type 5" => (5, 8),
            "type 7" => (7, 8),
            _ => (2, 8),
        };
        var header = new TestPngBuilder(4, 2, type, depth).Header(
            compression: (byte)(kind == "compression 1" ? 1 : 0),
            filter: (byte)(kind == "filter 1" ? 1 : 0),
            interlace: (byte)(kind == "interlace 2" ? 2 : 0));
        if (kind == "width 0")
        {
            BinaryPrimitives.WriteUInt32BigEndian(header, 0);
        }

        if (kind == "height 2^31")
        {
            BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4), 0x8000_0000);
        }

        var file = TestPngBuilder.Png(TestPngBuilder.ChunkBytes("IHDR", header), TestPngBuilder.ChunkBytes("IDAT", [1, 2, 3]), TestPngBuilder.ChunkBytes("IEND", []));

        Assert.Equal(Damaged + message, Assert.Throws<InvalidDataException>(() => PngImage.Read(file)).Message);
    }

    public static TheoryData<string> Damages => new()
    {
        "chunk past the end",
        "chunk header cut",
        "type not letters",
        "IHDR CRC",
        "PLTE CRC",
        "IDAT CRC",
        "IEND CRC",
        "tRNS CRC",
        "not IHDR first",
        "IHDR of 12 bytes",
        "second IHDR",
        "second PLTE",
        "PLTE after IDAT",
        "IDATs apart",
        "palette without PLTE",
        "PLTE of 4 bytes",
        "PLTE too long for its depth",
        "no IDAT",
        "no IEND",
        "not zlib",
        "filter type 5",
    };

    [Theory]
    [MemberData(nameof(Damages))]
    public void ItRefusesADamagedFile(string damage)
    {
        var grey = new TestPngBuilder(4, 3, 0, 8);
        var palette = new TestPngBuilder(4, 3, 3, 1);
        byte[] Ihdr(TestPngBuilder builder) => TestPngBuilder.ChunkBytes("IHDR", builder.Header());
        byte[] Plte(int entries = 2) => TestPngBuilder.ChunkBytes("PLTE", new byte[entries * 3]);
        var iend = TestPngBuilder.ChunkBytes("IEND", []);
        var idat = grey.ImageDataChunks().Single();
        var paletteIdat = palette.ImageDataChunks().Single();
        List<byte[]> chunks;
        string expected;
        switch (damage)
        {
            case "chunk past the end":
                chunks = [Ihdr(grey), [0, 0, 0, 100, (byte)'I', (byte)'D', (byte)'A', (byte)'T', 1, 2, 3]];
                expected = $"its chunk at byte {Offset(chunks, 1)} runs past the end of the file.";
                break;
            case "chunk header cut":
                chunks = [Ihdr(grey), [0, 0, 0, 1, (byte)'I']];
                expected = $"its chunk at byte {Offset(chunks, 1)} runs past the end of the file.";
                break;
            case "type not letters":
                chunks = [Ihdr(grey), TestPngBuilder.ChunkBytes("ID4T", [1]), idat, iend];
                expected = $"its chunk at byte {Offset(chunks, 1)} has a type that isn't four letters.";
                break;
            case "IHDR CRC":
                chunks = [TestPngBuilder.ChunkBytes("IHDR", grey.Header(), rightCrc: false), idat, iend];
                expected = "its 'IHDR' chunk at byte 8 has a wrong CRC.";
                break;
            case "PLTE CRC":
                chunks = [Ihdr(palette), TestPngBuilder.ChunkBytes("PLTE", new byte[6], rightCrc: false), paletteIdat, iend];
                expected = $"its 'PLTE' chunk at byte {Offset(chunks, 1)} has a wrong CRC.";
                break;
            case "IDAT CRC":
                chunks = [Ihdr(grey), [.. idat[..^1], (byte)(idat[^1] ^ 1)], iend];
                expected = $"its 'IDAT' chunk at byte {Offset(chunks, 1)} has a wrong CRC.";
                break;
            case "IEND CRC":
                chunks = [Ihdr(grey), idat, TestPngBuilder.ChunkBytes("IEND", [], rightCrc: false)];
                expected = $"its 'IEND' chunk at byte {Offset(chunks, 2)} has a wrong CRC.";
                break;
            case "tRNS CRC":
                chunks = [Ihdr(grey), TestPngBuilder.ChunkBytes("tRNS", [0, 7], rightCrc: false), idat, iend];
                expected = $"its 'tRNS' chunk at byte {Offset(chunks, 1)} has a wrong CRC.";
                break;
            case "not IHDR first":
                chunks = [TestPngBuilder.ChunkBytes("gAMA", [0, 0, 0, 1]), Ihdr(grey), idat, iend];
                expected = "it doesn't start with IHDR.";
                break;
            case "IHDR of 12 bytes":
                chunks = [TestPngBuilder.ChunkBytes("IHDR", grey.Header()[..12]), idat, iend];
                expected = "its IHDR has a length of 12, not 13.";
                break;
            case "second IHDR":
                chunks = [Ihdr(grey), Ihdr(grey), idat, iend];
                expected = $"its 'IHDR' chunk at byte {Offset(chunks, 1)} is out of place.";
                break;
            case "second PLTE":
                chunks = [Ihdr(palette), Plte(), Plte(), paletteIdat, iend];
                expected = $"its 'PLTE' chunk at byte {Offset(chunks, 2)} is out of place.";
                break;
            case "PLTE after IDAT":
                chunks = [Ihdr(palette), Plte(), paletteIdat, Plte(), iend];
                expected = $"its 'PLTE' chunk at byte {Offset(chunks, 3)} is out of place.";
                break;
            case "IDATs apart":
                var parts = new TestPngBuilder(4, 3, 0, 8).IdatChunks(3).ImageDataChunks().ToList();
                chunks = [Ihdr(grey), parts[0], TestPngBuilder.ChunkBytes("tEXt", [(byte)'a', 0, (byte)'b']), .. parts.Skip(1), iend];
                expected = "its IDAT chunks don't follow one another.";
                break;
            case "palette without PLTE":
                chunks = [Ihdr(palette), paletteIdat, iend];
                expected = "its palette image has no PLTE.";
                break;
            case "PLTE of 4 bytes":
                chunks = [Ihdr(palette), TestPngBuilder.ChunkBytes("PLTE", new byte[4]), paletteIdat, iend];
                expected = "its PLTE has 4 bytes, which isn't 3 to 768 in threes, or more entries than its bit depth indexes.";
                break;
            case "PLTE too long for its depth":
                chunks = [Ihdr(palette), Plte(3), paletteIdat, iend];
                expected = "its PLTE has 9 bytes, which isn't 3 to 768 in threes, or more entries than its bit depth indexes.";
                break;
            case "no IDAT":
                chunks = [Ihdr(grey), iend];
                expected = "it has no IDAT.";
                break;
            case "no IEND":
                chunks = [Ihdr(grey), idat];
                expected = "it ends before its IEND.";
                break;
            case "not zlib":
                chunks = [Ihdr(grey), TestPngBuilder.ChunkBytes("IDAT", [1, 2, 3, 4, 5, 6, 7]), iend];
                expected = "its image data isn't zlib data.";
                break;
            default:
                chunks = [Ihdr(grey), .. new TestPngBuilder(4, 3, 0, 8).Filters(0, 5).ImageDataChunks(), iend];
                expected = "its row 2 has filter type 5, and PNG's are 0 to 4.";
                break;
        }

        var file = TestPngBuilder.Png([.. chunks]);

        Assert.Equal(Damaged + expected, Assert.Throws<InvalidDataException>(() => PngImage.Read(file)).Message);
    }

    [Fact]
    public void AnUnknownCriticalChunkIsNotSupported()
    {
        var file = new TestPngBuilder(4, 3, 0, 8).Chunk("ABcD", [1]).Build();

        Assert.Equal(
            "The PNG has a critical chunk 'ABcD' that the library doesn't know.",
            Assert.Throws<NotSupportedException>(() => PngImage.Read(file)).Message);
    }

    [Fact]
    public void AnUnknownAncillaryChunkIsSkippedUnchecked() =>
        Assert.Equal(4, PngImage.Read(new TestPngBuilder(4, 3, 0, 8).Chunk("teXt", [1, 2], rightCrc: false).Build()).PixelWidth);

    [Theory]
    [InlineData("tRNS of the wrong length")]
    [InlineData("tRNS after IDAT")]
    [InlineData("palette tRNS before PLTE")]
    [InlineData("tRNS on RGB with alpha")]
    [InlineData("pHYs of length 8")]
    [InlineData("PLTE in a grey image")]
    public void TheAncillaryChunksAreReadLeniently(string kind)
    {
        var grey = new TestPngBuilder(4, 3, 0, 8);
        var palette = new TestPngBuilder(4, 3, 3, 8);
        var iend = TestPngBuilder.ChunkBytes("IEND", []);
        var file = kind switch
        {
            "tRNS of the wrong length" => grey.Chunk("tRNS", [1, 2, 3]).Build(),
            "tRNS after IDAT" => TestPngBuilder.Png(
                [TestPngBuilder.ChunkBytes("IHDR", grey.Header()), .. grey.ImageDataChunks(), TestPngBuilder.ChunkBytes("tRNS", [0, 0]), iend]),
            "palette tRNS before PLTE" => TestPngBuilder.Png(
                [TestPngBuilder.ChunkBytes("IHDR", palette.Header()), TestPngBuilder.ChunkBytes("tRNS", [0]),
                    TestPngBuilder.ChunkBytes("PLTE", [1, 2, 3]), .. palette.ImageDataChunks(), iend]),
            "tRNS on RGB with alpha" => new TestPngBuilder(4, 3, 6, 8).Chunk("tRNS", [0, 0, 0, 0, 0, 0]).Build(),
            "pHYs of length 8" => grey.Chunk("pHYs", [0, 0, 11, 19, 0, 0, 11, 19]).Build(),
            _ => grey.Palette((1, 2, 3)).Build(),
        };

        var image = PngImage.Read(file);

        Assert.True(image.Transparency.IsEmpty);
        Assert.True(image.Palette.IsEmpty == (kind != "palette tRNS before PLTE"));
        Assert.Equal(kind == "tRNS on RGB with alpha", image.HasSoftMask);
        Assert.Equal(96, image.HorizontalResolution);
    }

    [Fact]
    public void ItReadsTheResolution()
    {
        var same = PngImage.Read(new TestPngBuilder(4, 3, 0, 8).Physical(2835, 2835, 1).Build());
        var unequal = PngImage.Read(new TestPngBuilder(4, 3, 0, 8).Physical(2835, 5670, 1).Build());
        var noUnit = PngImage.Read(new TestPngBuilder(4, 3, 0, 8).Physical(2835, 5670, 0).Build());

        Assert.Equal((72.009, 72.009), (Math.Round(same.HorizontalResolution, 9), Math.Round(same.VerticalResolution, 9)));
        Assert.Equal((72.009, 144.018), (Math.Round(unequal.HorizontalResolution, 9), Math.Round(unequal.VerticalResolution, 9)));
        Assert.Equal((96d, 96d), (noUnit.HorizontalResolution, noUnit.VerticalResolution));
    }

    [Fact]
    public void TheLimitCountsRowsAndTheMask()
    {
        Assert.Equal(16_384, PngImage.Read(new TestPngBuilder(16_384, 16_384, 0, 8).Build()).PixelHeight);

        var tooTall = new TestPngBuilder(16_384, 16_385, 0, 8).ImageData([1, 2, 3]).Build();
        Assert.Equal(
            "The PNG takes 268,451,840 bytes decoded, more than the 268,435,456 the library decodes.",
            Assert.Throws<NotSupportedException>(() => PngImage.Read(tooTall)).Message);

        Assert.Equal(8_193, PngImage.Read(new TestPngBuilder(16_384, 8_193, 3, 8).Palette((0, 0, 0)).Build()).PixelHeight);
        var masked = new TestPngBuilder(16_384, 8_193, 3, 8).Palette((0, 0, 0)).Transparency(255).ImageData([1, 2, 3]).Build();
        Assert.Equal(
            "The PNG takes 268,468,224 bytes decoded, more than the 268,435,456 the library decodes.",
            Assert.Throws<NotSupportedException>(() => PngImage.Read(masked)).Message);
    }

    // #131, a fuzz finding: rows the image data can't hold are refused before they are allocated. The finding's shape is
    // one row of 268,435,458 pixels at 4 bits, 134 MB, under the decoded limit, from a few bytes of zlib data.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RowsTheDataCantHoldAreRefusedBeforeTheyAreAllocated(bool interlaced)
    {
        var file = new TestPngBuilder(268_435_458, 1, 3, 4, interlaced).Palette((0, 0, 0))
            .ImageData(Zlib(new byte[100], CompressionLevel.SmallestSize)).Build();

        var before = GC.GetAllocatedBytesForCurrentThread();
        var error = Assert.Throws<InvalidDataException>(() => PngImage.Read(file));
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(Damaged + "its image data ends before its last row.", error.Message);
        Assert.True(allocated < 1 << 20, $"Refusing it allocated {allocated:N0} bytes.");
    }

    // #131's review: the zlib header is checked before the row bound, so a large image whose few bytes of data aren't zlib
    // data is refused as such. Moving the bound above the header's check fails this test (spec MN-03).
    [Fact]
    public void ALargePngWithABadZlibHeaderIsntZlibData()
    {
        var file = new TestPngBuilder(268_435_458, 1, 3, 4).Palette((0, 0, 0)).ImageData([0x79, 0x9C, 1, 2, 3]).Build();

        Assert.Equal(Damaged + "its image data isn't zlib data.", Assert.Throws<InvalidDataException>(() => PngImage.Read(file)).Message);
    }

    // #131: deflate inflates at most 1,032 bytes from each byte, and zlib's smallest level comes within 0.4% of it on
    // zeros. Such a PNG still reads, so a bound of 1,024 would fail here.
    [Fact]
    public void APngAsCompressedAsZlibGoesStillReads()
    {
        var zlib = Zlib(new byte[16_000_001], CompressionLevel.SmallestSize);
        Assert.True(16_000_001 > 1_024L * zlib.Length, $"The data is only {16_000_001.0 / zlib.Length:F1} to 1.");

        Assert.Equal(16_000_000, PngImage.Read(new TestPngBuilder(16_000_000, 1, 0, 8).ImageData(zlib).Build()).PixelWidth);
    }

    [Theory]
    [InlineData(1, "its image data runs past its last row.")]
    [InlineData(-1, "its image data ends before its last row.")]
    [InlineData(0, "its image data isn't zlib data.")]
    public void InflatingStopsAtTheLastRow(int tail, string message)
    {
        var builder = new TestPngBuilder(4, 3, 0, 8).Pixels(new ushort[12]).RawTail(tail);
        if (tail == 0)
        {
            builder.BreakAdler();
        }

        var file = builder.Build();

        Assert.Equal(Damaged + message, Assert.Throws<InvalidDataException>(() => PngImage.Read(file)).Message);
    }

    // A zlib header that is valid but asks for a preset dictionary, which PNG forbids, or that zlib refuses outright, is
    // the PNG's damage, not zlib's own exception (P2.12 review).
    [Theory]
    [InlineData(new byte[] { 0x78, 0xBB, 0, 0, 0, 1, 1, 2, 3 })]
    [InlineData(new byte[] { 0x79, 0x9C, 1, 2, 3 })]
    [InlineData(new byte[] { 0x88, 0x98, 1, 2, 3 })]
    [InlineData(new byte[] { 0x78, 0x9D, 1, 2, 3 })]
    [InlineData(new byte[] { 0x78 })]
    public void AZlibHeaderPngDoesntAllowIsDamaged(byte[] zlib)
    {
        var file = new TestPngBuilder(4, 3, 0, 8).ImageData(zlib).Build();

        Assert.Equal(Damaged + "its image data isn't zlib data.", Assert.Throws<InvalidDataException>(() => PngImage.Read(file)).Message);
    }

    [Theory]
    [InlineData(8, 2, 2)]
    [InlineData(2, 3, 3)]
    public void APaletteIndexPastThePaletteIsDamaged(int depth, int entries, int index)
    {
        var builder = new TestPngBuilder(5, 2, 3, depth).Palette([.. Enumerable.Repeat(((byte)1, (byte)2, (byte)3), entries)]);
        var pixels = new ushort[10];
        pixels[7] = (ushort)index;
        var file = builder.Pixels(pixels).Build();

        Assert.Equal(
            $"{Damaged}a pixel's palette index {index} is past its palette's last, {entries - 1}.",
            Assert.Throws<InvalidDataException>(() => PngImage.Read(file)).Message);
    }

    // The call unfilters every row to read a palette's indices (ruling 5): a filter that unfilters wrong gives indices
    // past a palette of two entries.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EveryFilterUnfiltersRight(bool interlaced)
    {
        var pixels = Enumerable.Range(0, 13 * 11).Select(i => (ushort)((i * 7 / 3) % 2)).ToArray();
        var file = new TestPngBuilder(13, 11, 3, 8, interlaced).Palette((0, 0, 0), (255, 255, 255)).Pixels(pixels).Filters(0, 1, 2, 3, 4).Build();

        Assert.Equal(13, PngImage.Read(file).PixelWidth);
    }

    [Fact]
    public void ItReadsImageDataSplitAcrossChunks()
    {
        var builder = new TestPngBuilder(20, 10, 2, 8).IdatChunks(4);
        Assert.Equal(4, builder.ImageDataChunks().Count());

        Assert.Equal(20, PngImage.Read(builder.Build()).PixelWidth);
    }

    [Theory]
    [InlineData(1, 1, 2, 8)]
    [InlineData(3, 2, 2, 8)]
    [InlineData(9, 9, 2, 8)]
    [InlineData(1, 1, 0, 1)]
    [InlineData(3, 2, 0, 1)]
    [InlineData(9, 9, 0, 1)]
    public void TinyInterlacedImagesRead(int width, int height, int type, int depth) =>
        Assert.Equal(width, PngImage.Read(new TestPngBuilder(width, height, type, depth, interlaced: true).Build()).PixelWidth);

    private static int Offset(List<byte[]> chunks, int index) => 8 + chunks.Take(index).Sum(chunk => chunk.Length);

    private static byte[] Zlib(byte[] raw, CompressionLevel level)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, level))
        {
            zlib.Write(raw);
        }

        return output.ToArray();
    }
}
