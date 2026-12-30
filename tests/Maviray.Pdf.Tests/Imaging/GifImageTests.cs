using System.Buffers.Binary;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Validation;
using Maviray.Pdf.Tests.Writer;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>The GIF reader (P4 image formats spec, GF-01), against Pillow and against the pixels the files were built from.</summary>
public sealed class GifImageTests
{
    private const string Damaged = "The GIF is damaged: ";

    // Colours 0 to 3 of the smaller files.
    private static readonly (byte R, byte G, byte B)[] FourColours = [(255, 0, 0), (0, 160, 40), (20, 30, 200), (250, 251, 252)];

    // Every kind that Pillow reads as the file has it (P4.10 plan, What was measured).
    private static readonly Dictionary<string, Func<byte[]>> Kinds = new()
    {
        ["texture.gif"] = () => TestImages.Bytes("texture.gif"),
        ["texture-transparent.gif"] = () => TestImages.Bytes("texture-transparent.gif"),
        ["texture-frames.gif"] = () => TestImages.Bytes("texture-frames.gif"),
        ["2 colours"] = () => Noise(19, 13, 2).Build(),
        ["4 colours"] = () => Noise(19, 13, 4).Build(),
        ["8 colours"] = () => Noise(19, 13, 8).Build(),
        ["16 colours"] = () => Noise(19, 13, 16).Build(),
        ["256 colours"] = () => Noise(19, 13, 256).Build(),
        ["GIF87a"] = () => Noise(19, 13, 16).Version("GIF87a").Build(),
        ["interlaced, 1 row"] = () => Noise(7, 1, 256).Interlaced().Build(),
        ["interlaced, 2 rows"] = () => Noise(7, 2, 256).Interlaced().Build(),
        ["interlaced, 3 rows"] = () => Noise(7, 3, 256).Interlaced().Build(),
        ["interlaced, 4 rows"] = () => Noise(7, 4, 256).Interlaced().Build(),
        ["interlaced, 5 rows"] = () => Noise(7, 5, 256).Interlaced().Build(),
        ["interlaced, 9 rows"] = () => Noise(7, 9, 256).Interlaced().Build(),
        ["interlaced, 90 rows"] = () => Noise(120, 90, 256).Interlaced().Build(),
        ["local table"] = () => Noise(19, 13, 4).LocalTable().Build(),
        ["both tables"] = () => WithGlobalTable(Noise(19, 13, 4).LocalTable().Build()),
        ["transparent"] = () => Noise(19, 13, 4).Transparent(2).Build(),
        ["blocks of 1 byte"] = () => Noise(19, 13, 16).BlockLength(1).Build(),
        ["full code table, cleared"] = () => Noise(120, 90, 256).Build(),
        ["full code table, kept"] = () => Noise(120, 90, 256).KeepFullTable().Build(),
    };

    public static TheoryData<string> KindNames => [.. Kinds.Keys];

    [Theory]
    [MemberData(nameof(KindNames))]
    public void EachKindMatchesPillow(string kind)
    {
        var file = Kinds[kind]();
        var path = GeneratedFiles.SaveAs(file, $"-{kind.Replace(' ', '-')}.gif");

        var expected = Pillow.ReadRgba(path);
        var image = GifImage.Read(file);

        Assert.Equal((expected.Width, expected.Height), (image.PixelWidth, image.PixelHeight));
        AssertSamePixels(expected.Samples, DecodedPixels.Rgba(image));
    }

    // The canvas that the frame leaves free is transparent, where Pillow fills it with the first colour.
    [Fact]
    public void TheFirstFrameIsPlacedOnItsCanvas()
    {
        var indices = Indices(9 * 6, 4);

        var image = GifImage.Read(new TestGifBuilder(9, 6, FourColours).Canvas(19, 13).At(5, 4).Pixels(indices).Build());

        Assert.Equal((19, 13), (image.PixelWidth, image.PixelHeight));
        Assert.True(image.HasSoftMask);
        var (colour, mask) = image.Decode();
        for (var y = 0; y < 13; y++)
        {
            for (var x = 0; x < 19; x++)
            {
                var inside = x is >= 5 and < 14 && y is >= 4 and < 10;
                var nearest = indices[(Math.Clamp(y - 4, 0, 5) * 9) + Math.Clamp(x - 5, 0, 8)];
                Assert.Equal((nearest, inside ? (byte)255 : (byte)0), (colour[(y * 19) + x], mask![(y * 19) + x]));
            }
        }
    }

    [Fact]
    public void TheCanvasGrowsToHoldTheFrame()
    {
        var indices = Indices(9 * 6, 4);

        var past = GifImage.Read(new TestGifBuilder(9, 6, FourColours).Canvas(4, 4).At(2, 1).Pixels(indices).Build());
        var none = GifImage.Read(new TestGifBuilder(9, 6, FourColours).Canvas(0, 0).Pixels(indices).Build());

        Assert.Equal((11, 7, true), (past.PixelWidth, past.PixelHeight, past.HasSoftMask));
        var (colour, mask) = past.Decode();
        Assert.Equal(indices[..9], colour[(11 + 2)..(11 + 11)]);
        Assert.Equal(new byte[13], mask![..13]);
        Assert.Equal(9 * 6, mask.Count(alpha => alpha == 255));
        Assert.Equal((9, 6, false), (none.PixelWidth, none.PixelHeight, none.HasSoftMask));
        Assert.Equal(indices, none.Decode().Colour);
    }

    [Fact]
    public void OnlyTransparencyInUseMakesAMask()
    {
        var indices = Indices(9 * 6, 3);

        var unused = GifImage.Read(new TestGifBuilder(9, 6, FourColours).Transparent(3).Pixels(indices).Build());
        var used = GifImage.Read(new TestGifBuilder(9, 6, FourColours).Transparent(1).Pixels(indices).Build());

        Assert.False(unused.HasSoftMask);
        Assert.Null(unused.Decode().Mask);
        Assert.True(used.HasSoftMask);
        var (colour, mask) = used.Decode();
        AssertWritten(indices, 1, colour);
        Assert.Equal(indices.Select(index => index == 1 ? (byte)0 : (byte)255), mask!);
    }

    // Old programs write such files, and browsers draw them.
    [Fact]
    public void ATransparentIndexPastThePaletteIsNoDamage()
    {
        var indices = Indices(9 * 6, 128);
        indices[7] = indices[20] = 200;

        var image = GifImage.Read(new TestGifBuilder(9, 6, Colours(128)).CodeSize(8).Transparent(200).Pixels(indices).Build());

        var (colour, mask) = image.Decode();
        AssertWritten(indices, 200, colour);
        Assert.Equal(indices.Select(index => index == 200 ? (byte)0 : (byte)255), mask!);
    }

    [Fact]
    public void OnlyTheFirstFrameIsRead()
    {
        var file = TestImages.Bytes("texture-frames.gif");
        var end = EndOfFirstFrame(file);
        var expected = GifImage.Read(file).Decode();
        byte[] spoiled = [.. file[..end], .. Enumerable.Repeat((byte)0xFF, file.Length - end)];

        Assert.InRange(end, 1, file.Length - 100);
        AssertSameSamples(expected, GifImage.Read(file[..end]).Decode());
        AssertSameSamples(expected, GifImage.Read(spoiled).Decode());
    }

    [Fact]
    public void TheLastControlExtensionBeforeTheImageCounts()
    {
        byte[] comment = [0x21, 0xFE, .. TestGifBuilder.Blocks(255, [.. "A comment"u8])];
        byte[] application = [0x21, 0xFF, 11, .. "NETSCAPE2.0"u8, .. TestGifBuilder.Blocks(255, 1, 0, 0)];
        byte[] text = [0x21, 0x01, 12, .. new byte[12], .. TestGifBuilder.Blocks(255, [.. "Plain text"u8])];
        var indices = Indices(9 * 6, 4);
        TestGifBuilder Builder() => new TestGifBuilder(9, 6, FourColours).Pixels(indices).Transparent(1).Before(comment);

        var second = GifImage.Read(Builder().Before(application).Transparent(2).Before(text).After(TestGifBuilder.GraphicControl(3)).Build());
        var none = GifImage.Read(Builder().Before(TestGifBuilder.GraphicControl(null)).Build());

        Assert.Equal(indices.Select(index => index == 2 ? (byte)0 : (byte)255), second.Decode().Mask!);
        Assert.False(none.HasSoftMask);
    }

    // Two codes of the table, one that isn't in it, and no end code.
    [Fact]
    public void BytesAfterTheLastPixelDontCount()
    {
        var builder = new TestGifBuilder(3, 2, FourColours);

        var image = GifImage.Read(builder.ImageData(TestGifBuilder.Codes(2, 4, 0, 1, 2, 3, 2, 1, 0, 9, 15)).Build());

        Assert.Equal([0, 1, 2, 3, 2, 1], image.Decode().Colour);
    }

    // The last pixel is in the third of the data's four bytes. Then come the end code, the empty block and the trailer, and in
    // the last file 300 bytes of padding. Nothing of the picture is missing, so the file isn't damaged (IF-02's note).
    [Theory]
    [InlineData("the trailer", 1)]
    [InlineData("the empty block", 2)]
    [InlineData("the end code", 3)]
    [InlineData("a block of padding", 100)]
    [InlineData("all the padding", 303)]
    public void AFileCutAfterTheLastPixelIsRead(string cut, int bytes)
    {
        var codes = TestGifBuilder.Codes(2, 4, 0, 1, 2, 3, 2, 1, 5);
        Assert.Equal(4, codes.Length);
        var file = new TestGifBuilder(3, 2, FourColours).ImageData(bytes < 100 ? codes : [.. codes, .. new byte[300]]).Build();

        var image = GifImage.Read(file[..^bytes]);

        Assert.True(image.Decode().Colour is [0, 1, 2, 3, 2, 1], cut);
    }

    public static TheoryData<string, string> Damages => new()
    {
        { "screen cut", "its screen descriptor runs past the end of the file" },
        { "global table cut", "its global colour table runs past the end of the file" },
        { "extension without its label", "its extension at byte 25 runs past the end of the file" },
        { "extension without a block", "its extension at byte 25 runs past the end of the file" },
        { "extension cut in a block", "its extension at byte 25 runs past the end of the file" },
        { "extension without its end", "its extension at byte 25 runs past the end of the file" },
        { "descriptor cut", "its image descriptor runs past the end of the file" },
        { "local table cut", "its local colour table runs past the end of the file" },
        { "no code size", "its image data runs past the end of the file" },
        { "no data after the code size", "its image data ends at pixel 0 of 6" },
        { "data cut before the last pixel", "its image data ends at pixel 4 of 6" },
        { "nothing after the table", "it has no image" },
        { "trailer before an image", "it has no image" },
        { "unknown block", "its block at byte 25 is of an unknown kind, 0x07" },
        { "control of 3 bytes", "its graphic control extension has 3 bytes, not 4" },
        { "control of no bytes", "its graphic control extension has 0 bytes, not 4" },
        { "width 0", "its first frame is 0 by 2 pixels" },
        { "height 0", "its first frame is 3 by 0 pixels" },
        { "no table", "its first frame has no colour table" },
        { "code size 1", "its code size is 1, not 2 to 8" },
        { "code size 9", "its code size is 9, not 2 to 8" },
        { "code past the table", "its image data has a wrong code at pixel 3" },
        { "code that adds itself, first", "its image data has a wrong code at pixel 0" },
        { "early end code", "its image data ends at pixel 4 of 6" },
        { "data that ends early", "its image data ends at pixel 4 of 6" },
        { "no data", "its image data ends at pixel 0 of 6" },
        { "index past the palette", "its first frame has colour 5 of a palette of 4" },
        { "index past the palette, not the transparent one", "its first frame has colour 5 of a palette of 4" },
    };

    // The screen descriptor ends at byte 13, and the global table of four colours at byte 25.
    [Theory]
    [MemberData(nameof(Damages))]
    public void EachDamageHasItsMessage(string damage, string problem)
    {
        var frame = new TestGifBuilder(3, 2, FourColours).Pixels(0, 1, 2, 3, 2, 1);
        var whole = frame.Build();
        TestGifBuilder Codes(params int[] codes) => new TestGifBuilder(3, 2, FourColours).ImageData(TestGifBuilder.Codes(2, codes));
        byte[] Extension(params byte[] bytes) => [.. whole[..25], .. bytes];
        var file = damage switch
        {
            "screen cut" => whole[..12],
            "global table cut" => whole[..24],
            "extension without its label" => Extension(0x21),
            "extension without a block" => Extension(0x21, 0xFE),
            "extension cut in a block" => Extension(0x21, 0xFE, 5, 1, 2),
            "extension without its end" => Extension(0x21, 0xFE, 2, 1, 2),
            "descriptor cut" => whole[..34],
            "local table cut" => new TestGifBuilder(3, 2, FourColours).LocalTable().Pixels(0, 1, 2, 3, 2, 1).Build()[..30],
            "no code size" => whole[..35],
            "no data after the code size" => whole[..36],
            "data cut before the last pixel" => whole[..^4],
            "nothing after the table" => whole[..25],
            "trailer before an image" => Extension(0x3B, 1, 2, 3),
            "unknown block" => Extension(0x07, 0),
            "control of 3 bytes" => Extension(0x21, 0xF9, 3, 1, 0, 0, 0),
            "control of no bytes" => Extension(0x21, 0xF9, 0),
            "width 0" => new TestGifBuilder(0, 2, FourColours).Canvas(3, 2).Build(),
            "height 0" => new TestGifBuilder(3, 0, FourColours).Canvas(3, 2).Build(),
            "no table" => new TestGifBuilder(3, 2).Pixels(0, 1, 2, 3, 2, 1).Build(),
            "code size 1" => frame.CodeSize(1).ImageData(1, 2).Build(),
            "code size 9" => frame.CodeSize(9).ImageData(1, 2).Build(),
            "code past the table" => Codes(4, 0, 1, 2, 9, 5).Build(),
            "code that adds itself, first" => Codes(4, 6, 5).Build(),
            "early end code" => Codes(4, 0, 1, 2, 3, 5, 0, 0).Build(),
            "data that ends early" => Codes(4, 0, 1, 2, 3).Build(),
            "no data" => Codes().Build(),
            "index past the palette" => frame.CodeSize(3).Pixels(0, 1, 5, 3, 2, 1).Build(),
            _ => frame.CodeSize(3).Transparent(6).Pixels(6, 1, 5, 3, 2, 1).Build(),
        };

        Assert.Equal($"{Damaged}{problem}.", Assert.Throws<InvalidDataException>(() => GifImage.Read(file)).Message);
    }

    [Fact]
    public void TheLimitIsWorkedOutFromTheHeader()
    {
        var early = new TestGifBuilder(16_384, 16_384, FourColours).Pixels(0, 1).Build();
        var over = new TestGifBuilder(16_384, 16_384, FourColours).Transparent(1).Pixels(0, 1).Build();
        var placed = new TestGifBuilder(1, 1, FourColours).Canvas(16_384, 16_384).Pixels(0).Build();

        Assert.Equal(
            $"{Damaged}its image data ends at pixel 2 of 268435456.",
            Assert.Throws<InvalidDataException>(() => GifImage.Read(early)).Message);
        const string TooLarge = "The GIF takes 536,870,912 bytes decoded, more than the 268,435,456 the library decodes.";
        Assert.Equal(TooLarge, Assert.Throws<NotSupportedException>(() => GifImage.Read(over)).Message);
        Assert.Equal(TooLarge, Assert.Throws<NotSupportedException>(() => GifImage.Read(placed)).Message);
    }

    [Fact]
    public void AHugeHeaderAllocatesNothing()
    {
        var early = new TestGifBuilder(16_384, 16_384, FourColours).Pixels(0, 1).Build();
        var over = new TestGifBuilder(65_535, 65_535, FourColours).Pixels(0, 1).Build();
        var before = GC.GetAllocatedBytesForCurrentThread();

        Assert.Throws<InvalidDataException>(() => GifImage.Read(early));
        Assert.Throws<NotSupportedException>(() => GifImage.Read(over));

        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 1 << 20);
    }

    [Fact]
    public void ItIsWrittenAsAPalette()
    {
        var indices = Indices(9 * 6, 4);
        const string Entries = "/Type /XObject /Subtype /Image /Width 9 /Height 6 /ColorSpace";
        const string Palette = "[/Indexed /DeviceRGB 3 <FF000000A028141EC8FAFBFC>]";

        var opaque = GifImage.Read(new TestGifBuilder(9, 6, FourColours).Pixels(indices).Build()).AsItIs(null);
        var masked = GifImage.Read(new TestGifBuilder(9, 6, FourColours).Transparent(2).Pixels(indices).Build()).AsItIs(null);

        foreach (var streams in new[] { opaque, masked })
        {
            Assert.Equal($"<<{Entries} {Palette} /BitsPerComponent 8>>", Serialized.Of(streams.Colours.Dictionary));
            Assert.Null(streams.Colours.EncodedWith);
        }

        Assert.Equal(indices, opaque.Colours.Data.ToArray());
        AssertWritten(indices, 2, masked.Colours.Data.ToArray());
        Assert.Null(opaque.Mask);
        Assert.Equal($"<<{Entries} /DeviceGray /BitsPerComponent 8>>", Serialized.Of(masked.Mask!.Dictionary));
        Assert.Equal(indices.Select(index => index == 2 ? (byte)0 : (byte)255), masked.Mask.Data.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItScalesAsAPngDoes(bool transparent)
    {
        var (colours, indices) = (Colours(16), Indices(24 * 18, 16));
        var gif = new TestGifBuilder(24, 18, colours).Pixels(indices);
        var png = new TestPngBuilder(24, 18, 3, 8).Palette(colours).Pixels([.. indices.Select(index => (ushort)index)]);
        if (transparent)
        {
            gif.Transparent(2);
            png.Transparency(255, 255, 0);
        }

        var expected = PngImage.Read(png.Build()).Downsampled(12, 9, 85, null, out _)!;
        var scaled = GifImage.Read(gif.Build()).Downsampled(12, 9, 85, null, out var problem)!;

        Assert.Null(problem);
        Assert.Equal(Serialized.Of(expected.Colours.Dictionary), Serialized.Of(scaled.Colours.Dictionary));
        Assert.Equal(expected.Colours.Data.ToArray(), scaled.Colours.Data.ToArray());
        Assert.Equal(transparent, scaled.Mask is not null);
        Assert.Equal(expected.Mask?.Data.ToArray(), scaled.Mask?.Data.ToArray());
    }

    [Fact]
    public void ItCopiesWhatItNeeds()
    {
        var file = TestImages.Bytes("texture-transparent.gif");
        var image = GifImage.Read(file);
        var (expected, palette) = (image.Decode(), image.Layout.Palette.ToArray());

        Array.Clear(file);

        AssertSameSamples(expected, image.Decode());
        Assert.Equal(palette, image.Layout.Palette.ToArray());
    }

    // Byte 12 is the pixel aspect ratio: here, pixels 2.5 times as wide as high.
    [Fact]
    public void ItHasNoSizeOrTurnOfItsOwn()
    {
        var file = new TestGifBuilder(3, 2, FourColours).Pixels(0, 1, 2, 3, 2, 1).Build();
        file[12] = 145;

        var image = GifImage.Read(file);

        Assert.Equal(("GIF", 1), (image.Format, image.Orientation));
        Assert.Equal((96d, 96d), (image.HorizontalResolution, image.VerticalResolution));
        Assert.Null(image.Profile);
        Assert.Null(image.IgnoredProfileReason);
        Assert.False(image.IsCmyk);
    }

    private static void AssertSameSamples((byte[] Colour, byte[]? Mask) expected, (byte[] Colour, byte[]? Mask) actual)
    {
        Assert.Equal(expected.Colour, actual.Colour);
        Assert.Equal(expected.Mask, actual.Mask);
    }

    // Under a transparent pixel is a visible one's colour, so its own index is nowhere.
    private static void AssertWritten(byte[] indices, byte transparent, byte[] colour)
    {
        Assert.Equal(indices.Length, colour.Length);
        Assert.DoesNotContain(transparent, colour);
        Assert.All(Enumerable.Range(0, indices.Length).Where(i => indices[i] != transparent), i => Assert.Equal(indices[i], colour[i]));
    }

    private static void AssertSamePixels(byte[] expected, byte[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (var i = 0; i < expected.Length; i += 4)
        {
            // The colour under a pixel that isn't seen is the file's own business.
            if (expected[i + 3] != 0 || actual[i + 3] != 0)
            {
                Assert.True(expected.AsSpan(i, 4).SequenceEqual(actual.AsSpan(i, 4)), $"pixel {i / 4}: {Pixel(expected)}, not {Pixel(actual)}");
            }

            string Pixel(byte[] samples) => string.Join(' ', samples[i..(i + 4)]);
        }
    }

    // The first image's data: its descriptor, its table and code size, and its blocks to the empty one.
    private static int EndOfFirstFrame(byte[] file)
    {
        var at = 13 + ((file[10] & 0x80) != 0 ? 3 << ((file[10] & 7) + 1) : 0);
        while (file[at] == 0x21)
        {
            at = EndOfBlocks(at + 2);
        }

        Assert.Equal(0x2C, file[at]);
        Assert.Equal(61, BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(at + 5)));
        return EndOfBlocks(at + 11 + ((file[at + 9] & 0x80) != 0 ? 3 << ((file[at + 9] & 7) + 1) : 0));

        int EndOfBlocks(int block)
        {
            for (; file[block] != 0; block += 1 + file[block])
            {
            }

            return block + 1;
        }
    }

    private static TestGifBuilder Noise(int width, int height, int colours) =>
        new TestGifBuilder(width, height, Colours(colours)).Pixels(Indices(width * height, colours));

    // The same file with a global table of four black colours, which its frame's own table replaces.
    private static byte[] WithGlobalTable(byte[] file) => [.. file[..10], 0x81, 0, 0, .. new byte[12], .. file[13..]];

    private static (byte R, byte G, byte B)[] Colours(int count)
    {
        var random = new Random(250);
        return [.. Enumerable.Range(0, count).Select(_ => ((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256)))];
    }

    private static byte[] Indices(int count, int top)
    {
        var random = new Random(251);
        return [.. Enumerable.Range(0, count).Select(_ => (byte)random.Next(top))];
    }
}
