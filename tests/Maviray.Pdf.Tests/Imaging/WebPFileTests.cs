using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// The chunks of a WebP (P4 image formats spec, WP-01): which of them give the canvas, the image, its place, the profile and
/// Exif. The image data is only a header here, with bytes after it that nothing reads.
/// </summary>
public sealed class WebPFileTests
{
    // An image of 13 by 7 pixels, in an odd number of bytes, and another of the same size.
    private static readonly byte[] Data = [1, 2, 3, 4, 5, 6, 7, 8];
    private static readonly byte[] Image = Lossless(13, 7, Data);
    private static readonly byte[] Other = Lossless(13, 7, 9, 9, 9);

    // The same two for lossy data, which is kept whole, and an image's alpha.
    private static readonly byte[] LossyData = [.. TestWebP.LossyHeader(13, 7, firstPartition: 2), 1, 2, 3];
    private static readonly byte[] LossyImage = TestWebP.Chunk("VP8 ", LossyData);
    private static readonly byte[] AlphaData = [1, 7, 8, 9];
    private static readonly byte[] AlphaChunk = TestWebP.Chunk("ALPH", AlphaData);

    private static readonly ExifData NoExif = new(1, null, null);
    private static readonly byte[] ExifBlock = TestJpegBuilder.ExifPayload(6, (300, 1), (300, 1), 2);

    // What is wrong with each file, after "The WebP is damaged: ".
    private static readonly Dictionary<string, (byte[] File, string Problem)> Damages = new()
    {
        ["the file cut short"] = (TestWebP.File(Image)[..^2], "its chunk at byte 0 is cut short"),
        ["the image without its last byte"] = (TestWebP.File(Other)[..^1], "its chunk at byte 12 is cut short"),
        ["the image and RIFF a byte longer"] = (Longer(TestWebP.File(Other), 4, 16), "its chunk at byte 12 is cut short"),
        ["RIFF a byte longer"] = (Longer(TestWebP.File(Other), 4), "its chunk at byte 28 is cut short"),
        ["a chunk's header without its last byte"] =
            (TestWebP.File(Image, TestWebP.Chunk("EXIF"))[..^1], "its chunk at byte 34 is cut short"),
        ["a frame's image without its last byte"] =
            (Animated(TestWebP.Frame(4, 6, 13, 7, Other))[..^1], "its chunk at byte 54 is cut short"),
        ["a frame's header without its last byte"] = (Animated(TestWebP.Frame(4, 6, 13, 7))[..^1], "its first frame has no image"),
        ["RIFF of 2 bytes"] = (WithRiffSize(2), "its RIFF chunk has 2 bytes, fewer than 4"),
        ["a chunk past the end"] = (TestWebP.File(Image, [.. "EXIF"u8, 3, 0, 0, 0, 1, 2]), "its chunk at byte 34 is cut short"),
        ["a chunk of 4 GiB"] = (TestWebP.File(Image, [.. "EXIF"u8, 255, 255, 255, 255, 1, 2]), "its chunk at byte 34 is cut short"),
        ["7 bytes in place of a chunk"] = (TestWebP.File(Image, [.. "EXIF"u8, 0, 0, 0]), "its chunk at byte 34 is cut short"),
        ["VP8X of 9 bytes"] = (TestWebP.File(TestWebP.Chunk("VP8X", new byte[9]), Image), "its VP8X chunk has 9 bytes, fewer than 10"),
        ["ANMF of 15 bytes"] = (Animated(TestWebP.Chunk("ANMF", new byte[15])), "its ANMF chunk has 15 bytes, fewer than 16"),
        ["a frame's chunk past its end"] =
            (Animated(TestWebP.Frame(0, 0, 13, 7, Image, [.. "ABCD"u8, 9, 0, 0, 0, 1, 2]), Image), "its chunk at byte 76 is cut short"),
        ["the second frame past the end"] =
            (Animated(TestWebP.Frame(0, 0, 13, 7, Image), TestWebP.Frame(0, 0, 13, 7, Other)[..^2]), "its chunk at byte 76 is cut short"),
        ["a profile first"] =
            (TestWebP.File(TestWebP.Chunk("ICCP", TestProfiles.DisplayP3V2), Image), "its first chunk isn't VP8X, VP8 or VP8L"),
        ["a frame first"] = (TestWebP.File(TestWebP.Frame(0, 0, 13, 7, Image)), "its first chunk isn't VP8X, VP8 or VP8L"),
        ["no chunk"] = (TestWebP.File(), "it has no image"),
        ["no image"] = (TestWebP.File(TestWebP.Extended(13, 7), TestWebP.Chunk("EXIF", ExifBlock)), "it has no image"),
        ["a frame without the animation flag"] =
            (TestWebP.File(TestWebP.Extended(13, 7), TestWebP.Frame(0, 0, 13, 7, Image)), "it has no image"),
        ["an animation without a frame"] = (Animated(Image), "it has no image"),
        ["a first frame without an image"] =
            (Animated(TestWebP.Frame(0, 0, 13, 7, TestWebP.Chunk("ABCD")), TestWebP.Frame(0, 0, 13, 7, Image)), "its first frame has no image"),
        ["a canvas too wide"] = (TestWebP.File(TestWebP.Extended(14, 7), Image), "its image is 13 by 7 pixels, on a canvas of 14 by 7"),
        ["a canvas too low"] = (TestWebP.File(TestWebP.Extended(13, 6), Image), "its image is 13 by 7 pixels, on a canvas of 13 by 6"),
        ["a frame too far right"] =
            (Animated(TestWebP.Frame(8, 6, 13, 7, Image)), "its first frame, 13 by 7 pixels at (8, 6), leaves its canvas of 20 by 15"),
        ["a frame too far down"] =
            (Animated(TestWebP.Frame(4, 10, 13, 7, Image)), "its first frame, 13 by 7 pixels at (4, 10), leaves its canvas of 20 by 15"),
        ["a frame's stated size too large"] =
            (Animated(TestWebP.Frame(4, 6, 17, 7, Image)), "its first frame, 17 by 7 pixels at (4, 6), leaves its canvas of 20 by 15"),
        ["a frame's image too large"] =
            (Animated(TestWebP.Frame(4, 6, 13, 7, Lossless(13, 10))), "its first frame, 13 by 10 pixels at (4, 6), leaves its canvas of 20 by 15"),
        ["data that starts with 0x2E"] =
            (TestWebP.File(TestWebP.Chunk("VP8L", 0x2E, 0, 0, 0, 0, 0)), "its image data starts with 0x2E, not 0x2F"),
        ["data without a byte"] = (TestWebP.File(TestWebP.Chunk("VP8L")), "its image data ends before its last pixel"),
        ["data of 4 bytes"] = (TestWebP.File(TestWebP.Chunk("VP8L", 0x2F, 0, 0, 0)), "its image data ends before its last pixel"),
        ["lossy data without a byte"] = (Lossy(), "its image data ends before its last pixel"),
        ["lossy data of 9 bytes"] = (Lossy(LossyData[..9]), "its image data ends before its last pixel"),
        ["a first partition a byte too long"] =
            (Lossy([.. TestWebP.LossyHeader(13, 7, firstPartition: 4), 1, 2, 3]), "its image data ends before its last pixel"),
        ["no key frame"] = (Lossy([(byte)(LossyData[0] | 1), .. LossyData[1..]]), "its image isn't a key frame"),
        ["a frame that isn't shown"] = (Lossy(TestWebP.LossyHeader(13, 7, shown: false)), "its image is marked as not shown"),
        ["another start code"] =
            (Lossy([.. LossyData[..3], 0x9D, 0x01, 0x2B, .. LossyData[6..]]), "its image data has the start code 9D 01 2B, not 9D 01 2A"),
        ["a width of 0"] = (Lossy(TestWebP.LossyHeader(0, 7)), "its image is 0 by 7 pixels"),
        ["a height of 0"] = (Lossy(TestWebP.LossyHeader(13, 0)), "its image is 13 by 0 pixels"),
        ["a canvas too wide for a lossy image"] =
            (TestWebP.File(TestWebP.Extended(14, 7), LossyImage), "its image is 13 by 7 pixels, on a canvas of 14 by 7"),
        ["a frame's lossy image too large"] =
            (Animated(TestWebP.Frame(4, 6, 13, 7, TestWebP.Chunk("VP8 ", TestWebP.LossyHeader(13, 10)))),
            "its first frame, 13 by 10 pixels at (4, 6), leaves its canvas of 20 by 15"),
        ["an empty alpha"] =
            (TestWebP.File(TestWebP.Extended(13, 7), TestWebP.Chunk("ALPH"), AlphaChunk, LossyImage), "its ALPH chunk is empty"),
        ["a frame's empty alpha"] =
            (Animated(TestWebP.Frame(4, 6, 13, 7, TestWebP.Chunk("ALPH"), LossyImage)), "its ALPH chunk is empty"),
    };

    public static TheoryData<string> DamageNames => [.. Damages.Keys];

    [Fact]
    public void ASimpleFileIsRead()
    {
        var file = WebPFile.Read(TestWebP.File(Image));

        AssertIs(file, 13, 7, 0, 0);
        Assert.False(file.Image.HasAlpha);
        Assert.Null(file.Profile);
        Assert.Null(file.IgnoredProfileReason);
        Assert.Equal(NoExif, file.Exif);
    }

    [Theory]
    [InlineData(1, 1, false)]
    [InlineData(16_384, 1, true)]
    [InlineData(1, 16_384, false)]
    [InlineData(5_000, 3_001, true)]
    public void TheHeaderGivesTheSizeAndTheAlphaBit(int width, int height, bool alpha) =>
        Assert.Equal(new Vp8lHeader(width, height, alpha), Vp8lHeader.Read([.. TestWebP.Header(width, height, alpha), 1]));

    // RFC 6386, section 9.1: the two bits above each side ask the player to scale the image, and don't count (WP-03).
    [Theory]
    [InlineData(0x00)]
    [InlineData(0xC0)]
    public void ALossyFileIsRead(byte scaling)
    {
        byte[] data = [.. LossyData];
        data[7] |= scaling;
        data[9] |= scaling;
        var image = TestWebP.Chunk("VP8 ", data);

        AssertIsLossy(WebPFile.Read(TestWebP.File(image)), 13, 7, 0, 0, data);
        AssertIsLossy(WebPFile.Read(TestWebP.File(TestWebP.Extended(13, 7), image, Other)), 13, 7, 0, 0, data);
        AssertIsLossy(WebPFile.Read(Animated(TestWebP.Frame(4, 6, 13, 7, image), TestWebP.Frame(0, 0, 13, 7, Image))), 20, 15, 4, 6, data);
    }

    [Theory]
    [InlineData(1, 1, 0, 0)]
    [InlineData(16_383, 1, 1, 7)]
    [InlineData(1, 16_383, 2, 300)]
    [InlineData(5_000, 3_001, 3, 70_000)]
    public void TheLossyHeaderGivesTheSizeAndTheFirstPartition(int width, int height, int version, int firstPartition) => Assert.Equal(
        new Vp8Header(width, height, firstPartition),
        Vp8Header.Read([.. TestWebP.LossyHeader(width, height, version, firstPartition), .. new byte[firstPartition]]));

    // The flag for transparency decides nothing. What isn't in the image's own place is skipped.
    [Fact]
    public void TheAlphaIsTheFirstBeforeTheImage()
    {
        var (other, unknown) = (TestWebP.Chunk("ALPH", 0, 1), TestWebP.Chunk("ABCD", 1));
        var (plain, flagged) = (TestWebP.Extended(13, 7), TestWebP.Extended(13, 7, TestWebP.Alpha));

        Assert.All(
            [
                TestWebP.File(flagged, AlphaChunk, LossyImage),
                TestWebP.File(plain, AlphaChunk, LossyImage),
                TestWebP.File(plain, AlphaChunk, other, LossyImage, other),
                TestWebP.File(plain, AlphaChunk, TestWebP.Chunk("ALPH"), LossyImage),
                TestWebP.File(plain, unknown, AlphaChunk, unknown, LossyImage),
                Animated(TestWebP.Frame(4, 6, 13, 7, AlphaChunk, unknown, other, LossyImage, other)),
                Animated(other, TestWebP.Frame(4, 6, 13, 7, AlphaChunk, LossyImage)),
            ],
            file => AssertAlpha(AlphaData, file));
        Assert.All(
            [
                TestWebP.File(LossyImage, AlphaChunk),
                TestWebP.File(flagged, LossyImage, AlphaChunk),
                TestWebP.File(flagged, LossyImage, TestWebP.Chunk("ALPH")),
                TestWebP.File(flagged, AlphaChunk, Image),
                TestWebP.File(flagged, TestWebP.Chunk("ALPH"), Image),
                Animated(AlphaChunk, TestWebP.Frame(4, 6, 13, 7, LossyImage, AlphaChunk)),
                Animated(TestWebP.Frame(4, 6, 13, 7, AlphaChunk, Image)),
            ],
            file => AssertAlpha([], file));
    }

    // Its flags for a profile, transparency, Exif and XMP decide nothing, nor do the reserved ones.
    [Theory]
    [InlineData(0x3C)]
    [InlineData(0x00)]
    [InlineData(0xFD)]
    public void AnExtendedFileIsRead(byte flags)
    {
        var file = WebPFile.Read(TestWebP.File(
            TestWebP.Extended(13, 7, flags),
            TestWebP.Chunk("ICCP", TestProfiles.DisplayP3V2),
            TestWebP.Chunk("ABCD", 1, 2, 3),
            Image,
            TestWebP.Chunk("EXIF", ExifBlock),
            TestWebP.Chunk("XMP ", [.. "<x/>"u8])));

        AssertIs(file, 13, 7, 0, 0);
        Assert.Equal(TestProfiles.DisplayP3V2, file.Profile?.Bytes.ToArray());
        Assert.Null(file.IgnoredProfileReason);
        Assert.Equal(new ExifData(6, 300, 300), file.Exif);
    }

    [Fact]
    public void ALongerVp8xIsReadByItsFirstTenBytes()
    {
        var extended = TestWebP.Extended(13, 7)[8..];

        AssertIs(WebPFile.Read(TestWebP.File(TestWebP.Chunk("VP8X", [.. extended, 1, 2, 3, 4]), Image)), 13, 7, 0, 0);
    }

    // The size stated for the frame differs from its image's in the second kind, where the image's counts. The second frame's
    // contents aren't chunks in the third, and nothing reads them.
    [Fact]
    public void TheFirstFrameIsFound()
    {
        var second = TestWebP.Frame(0, 0, 13, 7, Other);
        byte[][] files =
        [
            Animated(TestWebP.Chunk("ANIM", new byte[6]), TestWebP.Frame(4, 6, 13, 7, Image), second),
            Animated(TestWebP.Frame(4, 6, 12, 8, Image), second),
            Animated(TestWebP.Frame(4, 6, 13, 7, TestWebP.Chunk("ABCD", 1), Image, Other), TestWebP.Frame(0, 0, 13, 7, [1, 2, 3])),
        ];

        Assert.All(files, file => AssertIs(WebPFile.Read(file), 20, 15, 4, 6));
    }

    [Fact]
    public void WhatIsNotTheImageIsSkipped()
    {
        var frame = TestWebP.Frame(0, 0, 13, 7, Other);

        AssertIs(WebPFile.Read(TestWebP.File(Image, Other)), 13, 7, 0, 0);
        AssertIs(WebPFile.Read(TestWebP.File(Image, TestWebP.Chunk("VP8 ", 1, 2))), 13, 7, 0, 0);
        AssertIs(WebPFile.Read(TestWebP.File(Image, TestWebP.Extended(20, 15))), 13, 7, 0, 0);
        AssertIs(WebPFile.Read(TestWebP.File(TestWebP.Extended(13, 7), TestWebP.Chunk("ALPH", 0, 1), Image)), 13, 7, 0, 0);
        AssertIs(WebPFile.Read(TestWebP.File(TestWebP.Extended(13, 7), frame, Image)), 13, 7, 0, 0);
        AssertIs(WebPFile.Read(Animated(Other, TestWebP.Frame(4, 6, 13, 7, Image))), 20, 15, 4, 6);
    }

    [Fact]
    public void ExifIsReadWithAndWithoutItsPrefix()
    {
        var turned = new ExifData(6, 300, 300);
        var (whole, bare) = (TestWebP.Chunk("EXIF", ExifBlock), TestWebP.Chunk("EXIF", ExifBlock[6..]));
        var other = TestWebP.Chunk("EXIF", TestJpegBuilder.ExifPayload(3));
        var extended = TestWebP.Extended(13, 7);

        Assert.Equal(turned, Exif(extended, Image, whole));
        Assert.Equal(turned, Exif(extended, Image, bare));
        Assert.Equal(turned, Exif(extended, whole, Image));
        Assert.Equal(turned, Exif(extended, bare, Image));
        Assert.Equal(turned, Exif(Image, bare));
        Assert.Equal(turned, Exif(extended, bare, Image, other));
        Assert.Equal(NoExif, Exif(extended, Image, TestWebP.Chunk("EXIF"), whole));
        Assert.Equal(NoExif, Exif(extended, Image, TestWebP.Chunk("EXIF", ExifBlock[..20])));
        Assert.Equal(NoExif, Exif(extended, Image, TestWebP.Chunk("EXIF", [.. "damaged"u8])));
    }

    [Fact]
    public void TheProfileIsTheFirstBeforeTheImage()
    {
        var (v2, v4) = (TestProfiles.DisplayP3V2, TestProfiles.DisplayP3V4);
        var (first, second) = (TestWebP.Chunk("ICCP", v2), TestWebP.Chunk("ICCP", v4));
        var damaged = TestWebP.Chunk("ICCP", new byte[40]);
        var extended = TestWebP.Extended(13, 7);

        AssertProfile(v2, null, extended, first, Image);
        AssertProfile(v2, "it has a second ICCP chunk", extended, first, second, Image);
        AssertProfile(v2, "it has a second ICCP chunk", extended, first, Image, second);
        AssertProfile(null, "its ICCP chunk comes after its image", extended, Image, first);
        AssertProfile(null, "its ICCP chunk comes after its image", extended, Image, first, second);
        AssertProfile(null, "the profile is damaged: it is shorter than 132 bytes", extended, damaged, Image);
        AssertProfile(null, "the profile is damaged: it is shorter than 132 bytes", extended, damaged, first, Image);
        AssertProfile(
            null, "the profile is for grey colours, and the image's are RGB", extended, TestWebP.Chunk("ICCP", TestProfiles.Grey), Image);

        var animation = TestWebP.Extended(13, 7, TestWebP.Animation);
        var frame = TestWebP.Frame(0, 0, 13, 7, Image);
        AssertProfile(v2, null, animation, first, frame);
        AssertProfile(null, "its ICCP chunk comes after its image", animation, frame, first);
    }

    [Fact]
    public void WhatFollowsTheFileIsIgnored()
    {
        var unpadded = Image[..^1];
        byte[][] files =
        [
            [.. TestWebP.File(Image), .. "hello"u8],
            TestWebP.File(unpadded),
            TestWebP.File(TestWebP.Extended(13, 7), unpadded),
        ];

        Assert.All(files, file => AssertIs(WebPFile.Read(file), 13, 7, 0, 0));
        AssertIs(WebPFile.Read(Animated(TestWebP.Frame(4, 6, 13, 7, unpadded))), 20, 15, 4, 6);
    }

    // RIFF's size, and a frame's, still count the byte that is missing.
    [Fact]
    public void ALostLastByteOfPaddingIsNoDamage()
    {
        var (extended, frame) = (TestWebP.Extended(13, 7), TestWebP.Frame(4, 6, 13, 7, Image));

        Assert.All(
            [TestWebP.File(Image), TestWebP.File(extended, Image), TestWebP.File(extended, Image, TestWebP.Chunk("ABCD", 1))],
            file => AssertIs(WebPFile.Read(file[..^1]), 13, 7, 0, 0));
        Assert.All(
            [Animated(frame), Animated(frame, frame), Animated(frame, TestWebP.Chunk("ABCD", 1))],
            file => AssertIs(WebPFile.Read(file[..^1]), 20, 15, 4, 6));
    }

    [Fact]
    public void ItKeepsItsOwnCopy()
    {
        var bytes = TestWebP.File(TestWebP.Extended(13, 7), TestWebP.Chunk("ICCP", TestProfiles.DisplayP3V2), Image);

        var file = WebPFile.Read(bytes);
        bytes.AsSpan().Clear();

        AssertIs(file, 13, 7, 0, 0);
        Assert.Equal(TestProfiles.DisplayP3V2, file.Profile?.Bytes.ToArray());
    }

    [Theory]
    [MemberData(nameof(DamageNames))]
    public void EachDamageHasItsMessage(string name)
    {
        var (file, problem) = Damages[name];

        var error = Assert.Throws<InvalidDataException>(() => WebPFile.Read(file));

        Assert.Equal($"The WebP is damaged: {problem}.", error.Message);
    }

    [Fact]
    public void EachRefusalNamesItsKind()
    {
        Assert.All([4, 7], version => Assert.Equal(
            $"The WebP has version {version} of the lossy format, which the library doesn't read.",
            Assert.Throws<NotSupportedException>(() => WebPFile.Read(Lossy(TestWebP.LossyHeader(13, 7, version)))).Message));
        Assert.Equal(
            "The WebP has version 5 of the lossless format, which the library doesn't read.",
            Assert.Throws<NotSupportedException>(
                () => WebPFile.Read(TestWebP.File(TestWebP.Chunk("VP8L", TestWebP.Header(13, 7, version: 5))))).Message);
    }

    [Fact]
    public void ItRefusesNull() => Assert.Throws<ArgumentNullException>(() => WebPFile.Read(null!));

    private static byte[] Lossless(int width, int height, params byte[] data) =>
        TestWebP.Chunk("VP8L", [.. TestWebP.Header(width, height), .. data]);

    private static byte[] Lossy(params byte[] data) => TestWebP.File(TestWebP.Chunk("VP8 ", data));

    // An animation on a canvas of 20 by 15.
    private static byte[] Animated(params byte[][] chunks) =>
        TestWebP.File([TestWebP.Extended(20, 15, TestWebP.Animation), .. chunks]);

    private static byte[] WithRiffSize(byte size)
    {
        var file = TestWebP.File(Image);
        file.AsSpan(4, 4).Clear();
        file[4] = size;
        return file;
    }

    // The file, with one more in each of the sizes at those places, which are below 255.
    private static byte[] Longer(byte[] file, params int[] sizes)
    {
        foreach (var at in sizes)
        {
            file[at]++;
        }

        return file;
    }

    private static ExifData Exif(params byte[][] chunks) => WebPFile.Read(TestWebP.File(chunks)).Exif;

    private static void AssertProfile(byte[]? profile, string? reason, params byte[][] chunks)
    {
        var file = WebPFile.Read(TestWebP.File(chunks));

        Assert.Equal(profile, file.Profile?.Bytes.ToArray());
        Assert.Equal(reason, file.IgnoredProfileReason);
    }

    // The canvas, the place on it of the image of 13 by 7, and that image's data.
    private static void AssertIs(WebPFile file, int width, int height, int x, int y)
    {
        Assert.Equal((width, height, x, y), (file.Width, file.Height, file.X, file.Y));
        Assert.Equal((13, 7, false), (file.Image.Width, file.Image.Height, file.Image.IsLossy));
        Assert.Equal(Data, file.Image.Data.ToArray());
    }

    private static void AssertIsLossy(WebPFile file, int width, int height, int x, int y, byte[] data)
    {
        Assert.Equal((width, height, x, y), (file.Width, file.Height, file.X, file.Y));
        Assert.Equal((13, 7, true), (file.Image.Width, file.Image.Height, file.Image.IsLossy));
        Assert.Equal(data, file.Image.Data.ToArray());
    }

    private static void AssertAlpha(byte[] expected, byte[] file)
    {
        var image = WebPFile.Read(file).Image;

        Assert.Equal(expected, image.Alpha.ToArray());
        Assert.Equal(expected.Length > 0, image.HasAlpha);
    }
}
