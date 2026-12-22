using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

public sealed class JpegProfileTests
{
    private const string NotWhole = "its ICC_PROFILE segments don't make one whole profile";

    [Fact]
    public void AProfileInOneSegmentIsKept()
    {
        var image = Read(Plain(3), TestProfiles.DisplayP3V4);

        Assert.NotNull(image.Profile);
        Assert.Equal(TestProfiles.DisplayP3V4, image.Profile.Bytes.ToArray());
        Assert.Equal(3, image.Profile.Components);
        Assert.Null(image.IgnoredProfileReason);
        Assert.Equal("JPEG", image.Format);
    }

    [Fact]
    public void ChunksAreJoinedInSequenceOrder()
    {
        var image = Read(Plain(4), TestProfiles.Cmyk, chunkSize: 3_000, order: [3, 1, 2]);

        Assert.NotNull(image.Profile);
        Assert.Equal(TestProfiles.Cmyk, image.Profile.Bytes.ToArray());
    }

    [Fact]
    public void ChunksOnBothSidesOfTheFrameAreJoined()
    {
        var profile = TestProfiles.DisplayP3V4;
        var file = new TestJpegBuilder()
            .App(2, ProfiledImages.IccChunk(1, 2, profile.AsSpan(0, 200)))
            .Tables()
            .Frame(16, 8)
            .App(2, ProfiledImages.IccChunk(2, 2, profile.AsSpan(200)))
            .Scan(1, 2, 3)
            .End()
            .Build();

        var image = JpegImage.Read(file);

        Assert.NotNull(image.Profile);
        Assert.Equal(profile, image.Profile.Bytes.ToArray());
        Assert.Equal(Plain(3), image.Data.ToArray());
    }

    [Theory]
    [InlineData("chunk 2 of 3 missing")]
    [InlineData("chunk 2 twice")]
    [InlineData("counts 3 and 4")]
    [InlineData("count 0")]
    [InlineData("a segment of 13 bytes")]
    [InlineData("sequence 0")]
    [InlineData("sequence 3 of 2")]
    [InlineData("a later segment of 13 bytes")]
    public void IncompleteChunksAreIgnored(string kind)
    {
        var profile = TestProfiles.Cmyk;
        var plain = Plain(4);
        var file = kind switch
        {
            "chunk 2 of 3 missing" => ProfiledImages.Jpeg(plain, profile, chunkSize: 3_000, order: [1, 3]),
            "chunk 2 twice" => ProfiledImages.Jpeg(plain, profile, chunkSize: 3_000, order: [1, 2, 2]),
            "counts 3 and 4" => Chunks(plain, (1, 3, profile[..3_000]), (2, 4, profile[3_000..6_000]), (3, 3, profile[6_000..])),
            "count 0" => Chunks(plain, (1, 0, profile)),
            "sequence 0" => Chunks(plain, (0, 2, profile[..4_000]), (2, 2, profile[4_000..])),
            "sequence 3 of 2" => Chunks(plain, (1, 2, profile[..4_000]), (3, 2, profile[4_000..])),
            "a later segment of 13 bytes" =>
                [.. new TestJpegBuilder().App(2, ProfiledImages.IccChunk(1, 2, profile.AsSpan(0, 4_000))).App(2, [.. "ICC_PROFILE\0"u8, 2]).Build(), .. plain[2..]],
            _ => [.. plain[..2], 0xFF, 0xE2, 0x00, 0x0F, .. "ICC_PROFILE\0"u8, 1, .. plain[2..]],
        };

        var image = JpegImage.Read(file);

        Assert.Null(image.Profile);
        Assert.Equal(NotWhole, image.IgnoredProfileReason);
        Assert.Equal(plain, image.Data.ToArray());
    }

    [Fact]
    public void AnApp2OfAnotherKindIsNoProfile()
    {
        var plain = Plain(3);
        byte[] file = [.. plain[..2], 0xFF, 0xE2, 0x00, 0x09, .. "FPXR\0"u8, 0, 1, .. plain[2..]];

        var image = JpegImage.Read(file);

        Assert.Null(image.Profile);
        Assert.Null(image.IgnoredProfileReason);
        Assert.Equal(plain, image.Data.ToArray());
    }

    [Fact]
    public void TheProfileMustBeTheImagesColourSpace()
    {
        Assert.NotNull(Read(Plain(1), TestProfiles.Grey).Profile);
        Assert.NotNull(Read(Plain(3), TestProfiles.DisplayP3V4).Profile);
        Assert.NotNull(Read(Plain(4), TestProfiles.Cmyk).Profile);

        var image = Read(Plain(1), TestProfiles.DisplayP3V4);

        Assert.Null(image.Profile);
        Assert.Equal("the profile is for RGB colours, and the image's are grey", image.IgnoredProfileReason);
    }

    [Fact]
    public void ADamagedProfileIsIgnoredAndTheImageReads()
    {
        var profile = TestProfiles.DisplayP3V2;
        profile[36] = (byte)'x';

        var image = Read(Plain(3), profile);

        Assert.Null(image.Profile);
        Assert.Equal("the profile is damaged: it has no 'acsp' signature", image.IgnoredProfileReason);
        Assert.Equal(16, image.PixelWidth);
    }

    [Fact]
    public void AJpegWithoutAProfileHasNone()
    {
        var image = JpegImage.Read(Plain(3));

        Assert.Null(image.Profile);
        Assert.Null(image.IgnoredProfileReason);
    }

    // A JPEG of 16 x 8 pixels with the components given, with nothing the reader leaves out of Data.
    private static byte[] Plain(int components) =>
        new TestJpegBuilder().Tables().Frame(16, 8, components).Scan(1, 2, 3).End().Build();

    // Reads the plain file with the profile put in, and checks that Data is the plain file.
    private static JpegImage Read(byte[] plain, byte[] profile, int chunkSize = 65_519, int[]? order = null)
    {
        var image = JpegImage.Read(ProfiledImages.Jpeg(plain, profile, chunkSize, order));
        Assert.Equal(plain, image.Data.ToArray());
        return image;
    }

    // The plain file with ICC_PROFILE chunks of the sequence numbers, counts and parts given, right after SOI.
    private static byte[] Chunks(byte[] plain, params (int Sequence, int Count, byte[] Part)[] chunks)
    {
        var builder = new TestJpegBuilder();
        foreach (var (sequence, count, part) in chunks)
        {
            builder.App(2, ProfiledImages.IccChunk(sequence, count, part));
        }

        return [.. builder.Build(), .. plain[2..]];
    }
}
