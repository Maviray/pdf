using System.IO.Compression;
using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

public sealed class PngProfileTests
{
    private const string Misplaced = "its iCCP chunk comes after PLTE or IDAT";
    private const string DamagedChunk = "its iCCP chunk is damaged";

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(6)]
    public void AnIccpChunkBeforeTheImageDataIsKept(int colourType)
    {
        var profile = colourType is 0 or 4 ? TestProfiles.Grey : TestProfiles.DisplayP3V2;
        var plain = Plain(colourType).Build();

        var image = Read(ProfiledImages.Png(plain, profile), plain);

        Assert.NotNull(image.Profile);
        Assert.Equal(profile, image.Profile.Bytes.ToArray());
        Assert.Null(image.IgnoredProfileReason);
        Assert.Equal("PNG", image.Format);
    }

    [Fact]
    public void AnIccpChunkAfterPlteIsIgnored()
    {
        var file = Plain(3).Chunk("iCCP", ProfiledImages.IccpData(TestProfiles.DisplayP3V2)).Build();

        var image = Read(file, Plain(3).Build());

        Assert.Null(image.Profile);
        Assert.Equal(Misplaced, image.IgnoredProfileReason);
    }

    [Fact]
    public void AnIccpChunkAfterTheImageDataIsIgnored()
    {
        var plain = Plain(2).Build();
        var iccp = TestPngBuilder.ChunkBytes("iCCP", ProfiledImages.IccpData(TestProfiles.DisplayP3V2));
        byte[] file = [.. plain[..^12], .. iccp, .. plain[^12..]];

        var image = Read(file, plain);

        Assert.Null(image.Profile);
        Assert.Equal(Misplaced, image.IgnoredProfileReason);
    }

    [Fact]
    public void AnIccpChunkAfterAMisplacedOneIsNotUsed()
    {
        var data = ProfiledImages.IccpData(TestProfiles.DisplayP3V2);
        var file = Plain(3).Chunk("iCCP", data).Chunk("iCCP", data).Build();

        var image = Read(file, Plain(3).Build());

        Assert.Null(image.Profile);
        Assert.Equal(Misplaced, image.IgnoredProfileReason);
    }

    [Fact]
    public void AnIccpChunkWithAWrongCrcIsIgnored()
    {
        var file = Plain(2).Chunk("iCCP", ProfiledImages.IccpData(TestProfiles.DisplayP3V2), rightCrc: false).Build();

        var image = Read(file, Plain(2).Build());

        Assert.Null(image.Profile);
        Assert.Equal("its iCCP chunk has a wrong CRC", image.IgnoredProfileReason);
    }

    // P4.2 review, minor 4: only the first iCCP chunk can give the profile, so a sound one after a chunk with a wrong
    // CRC isn't used, and the first chunk's reason is given.
    [Fact]
    public void AnIccpChunkAfterOneWithAWrongCrcIsNotUsed()
    {
        var data = ProfiledImages.IccpData(TestProfiles.DisplayP3V2);
        var file = Plain(2).Chunk("iCCP", data, rightCrc: false).Chunk("iCCP", data).Build();

        var image = Read(file, Plain(2).Build());

        Assert.Null(image.Profile);
        Assert.Equal("its iCCP chunk has a wrong CRC", image.IgnoredProfileReason);
    }

    [Fact]
    public void ASecondIccpChunkIsIgnored()
    {
        var file = Plain(2)
            .Chunk("iCCP", ProfiledImages.IccpData(TestProfiles.DisplayP3V2))
            .Chunk("iCCP", ProfiledImages.IccpData(TestProfiles.DisplayP3V4))
            .Build();

        var image = Read(file, Plain(2).Build());

        Assert.NotNull(image.Profile);
        Assert.Equal(TestProfiles.DisplayP3V2, image.Profile.Bytes.ToArray());
        Assert.Equal("it has a second iCCP chunk", image.IgnoredProfileReason);
    }

    [Theory]
    [InlineData("a name of 0 bytes")]
    [InlineData("a name of 80 bytes")]
    [InlineData("no zero byte")]
    [InlineData("method 1")]
    [InlineData("zlib data that isn't deflate")]
    [InlineData("a preset dictionary")]
    public void ADamagedIccpChunkIsIgnored(string kind)
    {
        var profile = TestProfiles.DisplayP3V2;
        var data = kind switch
        {
            "a name of 0 bytes" => ProfiledImages.IccpData(profile, name: ""),
            "a name of 80 bytes" => ProfiledImages.IccpData(profile, name: new string('a', 80)),
            "no zero byte" => "ICC profile"u8.ToArray(),
            "method 1" => ProfiledImages.IccpData(profile, method: 1),
            "zlib data that isn't deflate" => [.. "ICC profile"u8, 0, 0, 0x78, 0x9C, 0xFF, 0xFF],
            _ => [.. "ICC profile"u8, 0, 0, 0x78, 0xBB, 0, 0, 0, 0],
        };

        var image = Read(Plain(2).Chunk("iCCP", data).Build(), Plain(2).Build());

        Assert.Null(image.Profile);
        Assert.Equal(DamagedChunk, image.IgnoredProfileReason);
    }

    // A profile inflates one byte past the limit, and no further: 256 MiB of zeros would allocate far more.
    [Fact]
    public void AProfileThatInflatesPastTheLimitIsIgnoredWithoutInflatingIt()
    {
        byte[] data = [.. "ICC profile"u8, 0, 0, .. ZlibOfZeros(268_435_456)];
        var plain = Plain(2).Build();
        var file = Plain(2).Chunk("iCCP", data).Build();

        var before = GC.GetAllocatedBytesForCurrentThread();
        var image = PngImage.Read(file);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Null(image.Profile);
        Assert.Equal("the profile is larger than 16 MiB", image.IgnoredProfileReason);
        Assert.True(allocated < 64L << 20, $"Reading it allocated {allocated:N0} bytes.");
        Assert.Equal(PngImage.Read(plain).ImageData.ToArray(), image.ImageData.ToArray());
    }

    [Fact]
    public void AProfileOfTheLimitIsKept()
    {
        var profile = new TestProfileBuilder("RGB ").Length(16_777_216).Build();
        var plain = Plain(2).Build();

        var image = Read(ProfiledImages.Png(plain, profile), plain);

        Assert.NotNull(image.Profile);
        Assert.Equal(16_777_216, image.Profile.Bytes.Length);
    }

    // A grey image, with or without alpha, takes a grey profile, and every other kind an RGB one, a palette's too.
    [Theory]
    [InlineData(0, "Display P3", "the profile is for RGB colours, and the image's are grey")]
    [InlineData(4, "Display P3", "the profile is for RGB colours, and the image's are grey")]
    [InlineData(2, "sGrey", "the profile is for grey colours, and the image's are RGB")]
    [InlineData(3, "sGrey", "the profile is for grey colours, and the image's are RGB")]
    [InlineData(6, "sGrey", "the profile is for grey colours, and the image's are RGB")]
    [InlineData(2, "CMYK", "the profile is for CMYK colours, and the image's are RGB")]
    public void TheProfileMustBeTheImagesColourSpace(int colourType, string profileName, string reason)
    {
        var plain = Plain(colourType).Build();
        var profile = profileName switch { "sGrey" => TestProfiles.Grey, "CMYK" => TestProfiles.Cmyk, _ => TestProfiles.DisplayP3V2 };

        var image = Read(ProfiledImages.Png(plain, profile), plain);

        Assert.Null(image.Profile);
        Assert.Equal(reason, image.IgnoredProfileReason);
    }

    [Fact]
    public void APngWithoutAProfileHasNone()
    {
        var image = PngImage.Read(Plain(2).Build());

        Assert.Null(image.Profile);
        Assert.Null(image.IgnoredProfileReason);
    }

    // A PNG of 4 x 4 pixels at 8 bits of the colour type given, with a palette of two entries for a palette image.
    private static TestPngBuilder Plain(int colourType)
    {
        var builder = new TestPngBuilder(4, 4, colourType, 8);
        return colourType == 3 ? builder.Palette((0, 0, 0), (255, 255, 255)) : builder;
    }

    // Reads the file, and checks that its image data is the plain file's.
    private static PngImage Read(byte[] file, byte[] plain)
    {
        var image = PngImage.Read(file);
        Assert.Equal(PngImage.Read(plain).ImageData.ToArray(), image.ImageData.ToArray());
        return image;
    }

    // Zlib data at the smallest size that inflates to the zeros given, compressed a mebibyte at a time.
    private static byte[] ZlibOfZeros(long count)
    {
        var zeros = new byte[1 << 20];
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.SmallestSize))
        {
            for (var written = 0L; written < count; written += zeros.Length)
            {
                zlib.Write(zeros, 0, (int)Math.Min(zeros.Length, count - written));
            }
        }

        return output.ToArray();
    }
}
