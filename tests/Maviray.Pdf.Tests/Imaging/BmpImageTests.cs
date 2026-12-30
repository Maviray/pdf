using System.Buffers.Binary;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Validation;
using Maviray.Pdf.Tests.Writer;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>The BMP reader (P4 image formats spec, BP-01), against Pillow and against the pixels the files were built from.</summary>
public sealed class BmpImageTests
{
    private const string Damaged = "The BMP is damaged: ";
    private const uint Linked = 0x4C494E4B;

    // Blue first in the file, as 24 bits and most files have it, with the alpha of 32 bits last.
    private static readonly uint[] BlueFirst = [0xFF0000, 0xFF00, 0xFF, 0xFF000000];
    private static readonly uint[] RedFirst = [0xFF, 0xFF00, 0xFF0000, 0xFF000000];

    private static readonly (byte R, byte G, byte B)[] FiveColours = [(255, 0, 0), (0, 160, 40), (20, 30, 200), (250, 251, 252), (9, 8, 7)];

    // Every kind that Pillow reads as the file has it (P4.10 plan, What was measured).
    private static readonly Dictionary<string, Func<byte[]>> Kinds = MakeKinds();

    public static TheoryData<string> KindNames => [.. Kinds.Keys];

    [Theory]
    [MemberData(nameof(KindNames))]
    public void EachKindMatchesPillow(string kind)
    {
        var file = Kinds[kind]();
        var path = GeneratedFiles.SaveAs(file, $"-{kind.Replace(' ', '-')}.bmp");

        var expected = Pillow.ReadRgba(path);
        var image = BmpImage.Read(file);

        Assert.Equal((expected.Width, expected.Height), (image.PixelWidth, image.PixelHeight));
        Assert.Equal(expected.Samples, DecodedPixels.Rgba(image));
    }

    // Pillow cuts off where BP-01 rounds, or refuses these masks.
    [Theory]
    [InlineData("5-5-5", 16, 40, new uint[] { 0x7C00, 0x3E0, 0x1F }, new uint[] { 3 << 10, 3 << 5, 3, 0x7FFF }, new byte[] { 25, 0, 0, 0, 25, 0, 0, 0, 25, 255, 255, 255 })]
    [InlineData("5-6-5", 16, 40, new uint[] { 0xF800, 0x7E0, 0x1F }, new uint[] { 3 << 11, 10 << 5, 3, 0xFFFF }, new byte[] { 25, 0, 0, 0, 40, 0, 0, 0, 25, 255, 255, 255 })]
    [InlineData("5-5-5-1", 16, 56, new uint[] { 0x7C00, 0x3E0, 0x1F, 0x8000 }, new uint[] { 0x8000 | (3 << 10), 0x8000 | (3 << 5), 0x8003, 0x7FFF }, new byte[] { 25, 0, 0, 0, 25, 0, 0, 0, 25, 0, 0, 25 })]
    [InlineData("4-4-4-4", 16, 56, new uint[] { 0xF00, 0xF0, 0xF, 0xF000 }, new uint[] { 0x1100, 0xF010, 0x2001, 0xFFF }, new byte[] { 17, 0, 0, 0, 17, 0, 0, 0, 17, 0, 0, 17 })]
    [InlineData("10-10-10-2", 32, 56, new uint[] { 0x3FF00000, 0xFFC00, 0x3FF, 0xC0000000 }, new uint[] { 0x60000000, 0xC0080000, 0x80000200, 0x3FFFFFFF }, new byte[] { 128, 0, 0, 0, 128, 0, 0, 0, 128, 0, 0, 128 })]
    [InlineData("no red", 32, 40, new uint[] { 0, 0xFF00, 0xFF }, new uint[] { 0xFFFFFFFF, 0x1234, 0, 0xFF0000 }, new byte[] { 0, 255, 255, 0, 0x12, 0x34, 0, 0, 0, 0, 0, 0 })]
    [InlineData("32 bits of blue", 32, 40, new uint[] { 0, 0, 0xFFFFFFFF }, new uint[] { 0xFFFFFFFF, 0x80000000, 0x7FFFFFFF, 0 }, new byte[] { 0, 0, 255, 0, 0, 128, 0, 0, 127, 0, 0, 0 })]
    public void OtherMasksAreScaledToTheNearest(string kind, int bits, int header, uint[] masks, uint[] pixels, byte[] expected)
    {
        var image = BmpImage.Read(new TestBmpBuilder(2, 2, bits).Header(header).Masks(masks).Values(pixels).Build());

        var (colour, mask) = image.Decode();

        Assert.True(expected.AsSpan().SequenceEqual(colour), $"{kind}: {string.Join(' ', colour)}");
        byte[]? alphas = kind switch
        {
            "5-5-5-1" => [255, 255, 255, 0],
            "4-4-4-4" => [17, 255, 34, 0],
            "10-10-10-2" => [85, 255, 170, 0],
            _ => null,
        };
        Assert.Equal(alphas, mask);
        Assert.Equal(new SampleLayout(2, 2, 3, 8, alphas is null ? 0 : 8, default), image.Layout);
    }

    // Many programs write an alpha mask and leave the alphas at 0, and browsers draw those files opaque.
    [Fact]
    public void AlphaCountsOnlyWhereItMeansSomething()
    {
        uint[] Pixels(params uint[] alphas) => [.. alphas.Select((alpha, i) => (alpha << 24) | (0x010203u * (uint)(i + 1)))];
        BmpImage Read(uint[] pixels, uint compression = 3) =>
            BmpImage.Read(new TestBmpBuilder(2, 2, 32).Header(124).Masks(BlueFirst).Compression(compression).Values(pixels).Build());

        var none = Read(Pixels(0, 0, 0, 0));
        var full = Read(Pixels(255, 255, 255, 255));
        var some = Read(Pixels(255, 0, 255, 255));
        var withoutBitfields = Read(Pixels(255, 128, 7, 255), compression: 0);

        foreach (var image in new[] { none, full, withoutBitfields })
        {
            Assert.Equal([1, 2, 3, 2, 4, 6, 3, 6, 9, 4, 8, 12], image.Decode().Colour);
        }

        Assert.Equal([1, 2, 3, 1, 2, 3, 3, 6, 9, 4, 8, 12], some.Decode().Colour);

        Assert.False(none.HasSoftMask);
        Assert.Null(none.Decode().Mask);
        Assert.False(full.HasSoftMask);
        Assert.Null(full.Decode().Mask);
        Assert.True(some.HasSoftMask);
        Assert.Equal([255, 0, 255, 255], some.Decode().Mask!);
        Assert.Equal([255, 128, 7, 255], withoutBitfields.Decode().Mask!);
    }

    // ImageMagick fills the masks in for files of 24 bits too.
    [Theory]
    [InlineData("24 bits", 24, 124, 0, new uint[] { 0xFF, 0xFF00, 0xFF0000, 0xFF000000 }, new uint[] { 0x112233, 0xFF0000 }, new byte[] { 0x11, 0x22, 0x33, 255, 0, 0 })]
    [InlineData("24 bits, with BITFIELDS", 24, 124, 3, new uint[] { 0xFF0000, 0xFF00, 0xFF, 0xFF000000 }, new uint[] { 0x112233, 0xFF0000 }, new byte[] { 0x11, 0x22, 0x33, 255, 0, 0 })]
    [InlineData("16 bits, alpha outside the pixel", 16, 124, 0, new uint[] { 0xFF0000, 0xFF00, 0xFF, 0xFF000000 }, new uint[] { 0xFC00, 0x1F }, new byte[] { 255, 0, 0, 0, 0, 255 })]
    [InlineData("16 bits, alpha on the colours", 16, 124, 0, new uint[] { 0, 0, 0, 0xF000 }, new uint[] { 0xFC00, 0x1F }, new byte[] { 255, 0, 0, 0, 0, 255 })]
    [InlineData("32 bits, alpha in two runs", 32, 56, 0, new uint[] { 0, 0, 0, 0xA0000000 }, new uint[] { 0x80112233, 0xFF0000 }, new byte[] { 0x11, 0x22, 0x33, 255, 0, 0 })]
    [InlineData("32 bits, no alpha mask", 32, 124, 3, new uint[] { 0xFF0000, 0xFF00, 0xFF, 0 }, new uint[] { 0x80112233, 0xFF0000 }, new byte[] { 0x11, 0x22, 0x33, 255, 0, 0 })]
    [InlineData("32 bits, a header without alpha", 32, 52, 3, new uint[] { 0xFF0000, 0xFF00, 0xFF }, new uint[] { 0x80112233, 0xFF0000 }, new byte[] { 0x11, 0x22, 0x33, 255, 0, 0 })]
    public void MasksThatDontCountAreIgnored(
        string kind, int bits, int header, uint compression, uint[] masks, uint[] pixels, byte[] expected)
    {
        var image = BmpImage.Read(new TestBmpBuilder(2, 1, bits).Header(header).Masks(masks).Compression(compression).Values(pixels).Build());

        Assert.False(image.HasSoftMask, kind);
        Assert.Equal(expected, image.Decode().Colour);
    }

    // The bottom row has a run and a delta, the next one ends early, and the bitmap ends in the one after that.
    [Fact]
    public void SkippedPixelsTakeTheFirstColour()
    {
        byte[] eight = [4, 1, 0, 2, 3, 1, 2, 2, 0, 0, 5, 3, 0, 1];
        byte[] four = [4, 0x12, 0, 2, 3, 1, 2, 0x23, 0, 0, 5, 0x34, 0, 1];
        byte[] Expected(params (int X, int Y, byte[] Pixels)[] runs)
        {
            var pixels = new byte[10 * 4];
            foreach (var (x, y, run) in runs)
            {
                run.CopyTo(pixels, (y * 10) + x);
            }

            return pixels;
        }

        var ofEight = BmpImage.Read(new TestBmpBuilder(10, 4, 8).Palette(FiveColours).Compression(1).Data(eight).Build());
        var ofFour = BmpImage.Read(new TestBmpBuilder(10, 4, 4).Palette(FiveColours).Compression(2).Data(four).Build());

        Assert.Equal(Expected((0, 3, [1, 1, 1, 1]), (7, 2, [2, 2]), (0, 1, [3, 3, 3, 3, 3])), Indices(ofEight));
        Assert.Equal(Expected((0, 3, [1, 2, 1, 2]), (7, 2, [2, 3]), (0, 1, [3, 4, 3, 4, 3])), Indices(ofFour));
    }

    // Pillow 12.1.1, which CI has, loses the last pixel of such a run at 4 bits, so the pixels are written out here. The bits
    // that pad a run hold a colour past the palette, which would be damage if it were read.
    [Fact]
    public void AnAbsoluteRunOfAnOddCountHasItsLastPixel()
    {
        byte[] three = [0, 3, 0x12, 0x3F, 5, 0x44, 0, 0];
        byte[] five = [0, 5, 0x12, 0x34, 0x1F, 0xFF, 3, 0x22, 0, 0];
        byte[] seven = [0, 7, 0x43, 0x21, 0x43, 0x2F, 1, 0x1F, 0, 1];

        var image = BmpImage.Read(new TestBmpBuilder(8, 3, 4).Palette(FiveColours).Compression(2).Data([.. three, .. five, .. seven]).Build());

        Assert.Equal([4, 3, 2, 1, 4, 3, 2, 1, 1, 2, 3, 4, 1, 2, 2, 2, 1, 2, 3, 4, 4, 4, 4, 4], Indices(image));
    }

    // What follows, here a run that would be damage, doesn't count.
    [Theory]
    [InlineData(new byte[] { 3, 1, 0, 0, 3, 2 })]
    [InlineData(new byte[] { 3, 1, 0, 0, 3, 2, 9, 9 })]
    [InlineData(new byte[] { 3, 1, 0, 0, 1, 2, 1, 2, 1, 2, 0, 0, 9, 9 })]
    public void RunLengthsEndWithTheLastPixel(byte[] data)
    {
        var image = BmpImage.Read(new TestBmpBuilder(3, 2, 8).Palette(FiveColours).Compression(1).Data(data).Build());

        Assert.Equal([2, 2, 2, 1, 1, 1], image.Decode().Colour);
    }

    // The pixels then follow what comes before them: the masks after a header of 40 bytes, or a palette that 24 bits don't use.
    [Theory]
    [InlineData("masks")]
    [InlineData("palette")]
    public void AnOffsetOf0IsWhereThePixelsFollow(string before)
    {
        TestBmpBuilder Make() => before == "masks"
            ? new TestBmpBuilder(5, 3, 16).Masks(0xF800, 0x7E0, 0x1F).Values(Random(15, 0x10000))
            : new TestBmpBuilder(5, 3, 24).Palette(FiveColours).Values(Random(15, 0x1000000));

        var expected = BmpImage.Read(Make().Build()).Decode().Colour;
        var colour = BmpImage.Read(Make().Offset(0).Build()).Decode().Colour;

        Assert.Equal(expected, colour);
    }

    [Fact]
    public void ThePaletteIsWhatTheFileHolds()
    {
        (byte R, byte G, byte B)[] many = [.. Enumerable.Range(0, 300).Select(i => ((byte)i, (byte)(i / 2), (byte)(255 - (i % 256))))];
        uint[] pixels = [0, 1, 2, 3, 4, 4];

        var ofMany = BmpImage.Read(new TestBmpBuilder(3, 2, 8).Palette(many).Values(pixels).Build());
        var ofOld = BmpImage.Read(new TestBmpBuilder(3, 2, 8).Header(12).Palette(FiveColours).Values(pixels).Build());
        var ofNone = BmpImage.Read(new TestBmpBuilder(3, 2, 4).Palette(many[..16]).ColoursUsed(0).Values(pixels).Build());

        Assert.Equal(Bytes(many[..256]), ofMany.Layout.Palette.ToArray());
        Assert.Equal(Bytes(FiveColours), ofOld.Layout.Palette.ToArray());
        Assert.Equal(Bytes(many[..16]), ofNone.Layout.Palette.ToArray());
        Assert.All([ofMany, ofOld, ofNone], image => Assert.Equal([0, 1, 2, 3, 4, 4], Indices(image)));
    }

    [Fact]
    public void TheProfileIsRead()
    {
        byte[] damaged = [.. TestProfiles.DisplayP3V2[..^1]];
        TestBmpBuilder Colours() => new TestBmpBuilder(2, 1, 24).Header(124).Values(1, 2);
        TestBmpBuilder Palette() => new TestBmpBuilder(2, 1, 8).Header(124).Palette(FiveColours).Values(1, 2);

        foreach (var file in new[] { Colours().Profile(TestProfiles.DisplayP3V2).Build(), Palette().Profile(TestProfiles.DisplayP3V2).Build() })
        {
            var image = BmpImage.Read(file);

            Assert.Equal(TestProfiles.DisplayP3V2, image.Profile!.Bytes.ToArray());
            Assert.Null(image.IgnoredProfileReason);
        }

        var ignored = BmpImage.Read(Colours().Profile(damaged).Build());
        Assert.Null(ignored.Profile);
        _ = IccProfile.Check(damaged, 3, out var reason);
        Assert.NotNull(reason);
        Assert.Equal(reason, ignored.IgnoredProfileReason);
        foreach (var file in new[] { Colours().Build(), Colours().Profile(TestProfiles.DisplayP3V2, Linked).Build(), Colours().Profile(TestProfiles.DisplayP3V2, 0).Build() })
        {
            var image = BmpImage.Read(file);

            Assert.Null(image.Profile);
            Assert.Null(image.IgnoredProfileReason);
        }
    }

    // A profile is never the reason an image is refused (IC-05): a file cut inside it still has every pixel, and
    // some writers count its place from the start of the file, not of the header.
    [Fact]
    public void AProfilePastTheEndOfTheFileIsIgnored()
    {
        const string Reason = "the profile is damaged: it runs past the end of the file";
        var whole = new TestBmpBuilder(2, 1, 24).Header(124).Values(1, 2).Profile(TestProfiles.DisplayP3V2).Build();
        byte[] With(int at, uint value)
        {
            var file = (byte[])whole.Clone();
            BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(at), value);
            return file;
        }

        var start = BinaryPrimitives.ReadUInt32LittleEndian(whole.AsSpan(14 + 112));
        foreach (var file in new[] { whole[..^1], whole[..^TestProfiles.DisplayP3V2.Length], With(14 + 112, start + 14), With(14 + 112, uint.MaxValue), With(14 + 116, uint.MaxValue) })
        {
            var image = BmpImage.Read(file);

            Assert.Null(image.Profile);
            Assert.Equal(Reason, image.IgnoredProfileReason);
            Assert.Equal([0, 0, 1, 0, 0, 2], image.Decode().Colour);
        }

        var diagnostics = new List<Diagnostic>();
        _ = Document.Create(document =>
        {
            document.Settings(settings => settings.OnDiagnostic(diagnostics.Add));
            document.Page(page => page.Content().Width(100).Image(whole[..^1]));
        }).ToBytes();
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticKind.ColorProfileIgnored, diagnostic.Kind);
        Assert.EndsWith($"has a colour profile that is ignored: {Reason}.", diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheResolutionIsRead()
    {
        BmpImage Read(int x, int y) => BmpImage.Read(new TestBmpBuilder(1, 1, 24).Resolution(x, y).Values(0).Build());

        var both = Read(5_669, 2_835);

        Assert.Equal(143.9926, both.HorizontalResolution, 1e-9);
        Assert.Equal(72.009, both.VerticalResolution, 1e-9);
        foreach (var image in new[] { Read(0, 2_835), Read(5_669, 0), Read(5_669, -1), Read(0, 0) })
        {
            Assert.Equal((96d, 96d), (image.HorizontalResolution, image.VerticalResolution));
        }

        Assert.Equal(("BMP", 1, false), (both.Format, both.Orientation, both.IsCmyk));
    }

    public static TheoryData<string, string> Damages => new()
    {
        { "no header", "its header runs past the end of the file" },
        { "header cut", "its header runs past the end of the file" },
        { "masks cut", "its header runs past the end of the file" },
        { "palette cut", "its palette runs past the end of the file" },
        { "pixels cut", "its pixels run past the end of the file" },
        { "pixels after the end", "its pixels run past the end of the file" },
        { "run lengths after the end", "its pixels run past the end of the file" },
        { "width 0", "it is 0 by 2 pixels" },
        { "width -3", "it is -3 by 2 pixels" },
        { "height 0", "it is 3 by 0 pixels" },
        { "width 0, old header", "it is 0 by 2 pixels" },
        { "RLE8 at 4 bits", "it is compressed as RLE8, which doesn't go with 4 bits a pixel" },
        { "RLE4 at 8 bits", "it is compressed as RLE4, which doesn't go with 8 bits a pixel" },
        { "BITFIELDS at 8 bits", "it is compressed as BITFIELDS, which doesn't go with 8 bits a pixel" },
        { "RLE8 from the top", "it is compressed as RLE8, which doesn't go with rows stored from the top" },
        { "RLE4 from the top", "it is compressed as RLE4, which doesn't go with rows stored from the top" },
        { "offset in the header", "its pixels start at byte 53, inside its header or palette" },
        { "offset in the masks", "its pixels start at byte 65, inside its header or palette" },
        { "offset in the palette", "its pixels start at byte 73, inside its header or palette" },
        { "offset in the old header", "its pixels start at byte 25, inside its header or palette" },
        { "red in two runs", "its red mask, 0x00FF00F0, isn't one run of bits inside a pixel" },
        { "green past 16 bits", "its green mask, 0x00010000, isn't one run of bits inside a pixel" },
        { "blue past 24 bits", "its blue mask, 0x01000000, isn't one run of bits inside a pixel" },
        { "alpha in two runs", "its alpha mask, 0xA0000000, isn't one run of bits inside a pixel" },
        { "masks that overlap", "its masks overlap" },
        { "alpha on a colour", "its masks overlap" },
        { "colour past a palette of 8 bits", "it has colour 5 of a palette of 5" },
        { "colour past a palette of 4 bits", "it has colour 6 of a palette of 5" },
        { "colour past a palette of 1 bit", "it has colour 1 of a palette of 1" },
        { "no palette in an old header", "it has colour 0 of a palette of 0" },
        { "colour past the palette in a run of 8 bits", "it has colour 5 of a palette of 5" },
        { "colour past the palette in a run of 4 bits", "it has colour 6 of a palette of 5" },
        { "colour past the palette, absolute", "it has colour 7 of a palette of 5" },
        { "run past the row", "its run lengths go past the image at byte 74" },
        { "pixels past the row", "its run lengths go past the image at byte 74" },
        { "delta past the row", "its run lengths go past the image at byte 74" },
        { "delta past the last row", "its run lengths go past the image at byte 74" },
        { "run lengths cut", "its run lengths end before the image does" },
        { "run lengths cut in a code", "its run lengths end before the image does" },
        { "run lengths cut in a delta", "its run lengths end before the image does" },
        { "run lengths cut in pixels", "its run lengths end before the image does" },
    };

    // Five colours end at byte 74, where the pixels start.
    [Theory]
    [MemberData(nameof(Damages))]
    public void EachDamageHasItsMessage(string damage, string problem)
    {
        TestBmpBuilder Of(int bits, int width = 3, int height = 2) => new TestBmpBuilder(width, height, bits).Palette(bits > 8 ? [] : FiveColours);
        byte[] Runs(int bits, params byte[] data) => Of(bits).Compression(bits == 8 ? 1u : 2u).Data(data).Build();
        byte[] Masked(int bits, params uint[] masks) => Of(bits).Header(masks.Length > 3 ? 56 : 40).Masks(masks).Values(new uint[6]).Build();
        var eight = Of(8).Values(0, 1, 2, 3, 4, 4).Build();
        var file = damage switch
        {
            "no header" => eight[..17],
            "header cut" => eight[..53],
            "masks cut" => Masked(16, 0x7C00, 0x3E0, 0x1F)[..65],
            "palette cut" => eight[..73],
            "pixels cut" => eight[..^2],
            "pixels after the end" => Of(8).Offset(1_000).Values(new uint[6]).Build(),
            "run lengths after the end" => Of(8).Compression(1).Offset(1_000).Data(0, 1).Build(),
            "width 0" => Of(8, width: 0).Build(),
            "width -3" => Of(8, width: -3).Build(),
            "height 0" => Of(8, height: 0).Build(),
            "width 0, old header" => Of(8, width: 0).Header(12).Build(),
            "RLE8 at 4 bits" => Of(4).Compression(1).Data(0, 1).Build(),
            "RLE4 at 8 bits" => Of(8).Compression(2).Data(0, 1).Build(),
            "BITFIELDS at 8 bits" => Of(8).Compression(3).Data(new byte[8]).Build(),
            "RLE8 from the top" => Of(8).Compression(1).TopDown().Data(0, 1).Build(),
            "RLE4 from the top" => Of(4).Compression(2).TopDown().Data(0, 1).Build(),
            "offset in the header" => Of(24).Offset(53).Values(new uint[6]).Build(),
            "offset in the masks" => Of(16).Masks(0x7C00, 0x3E0, 0x1F).Offset(65).Values(new uint[6]).Build(),
            "offset in the palette" => Of(8).Offset(73).Values(new uint[6]).Build(),
            "offset in the old header" => Of(8).Header(12).Offset(25).Values(new uint[6]).Build(),
            "red in two runs" => Masked(32, 0xFF00F0, 0xF00, 0xF),
            "green past 16 bits" => Masked(16, 0x7C00, 0x10000, 0x1F),
            "blue past 24 bits" => Masked(24, 0xFF0000, 0xFF00, 0x1000000),
            "alpha in two runs" => Masked(32, 0xFF0000, 0xFF00, 0xFF, 0xA0000000),
            "masks that overlap" => Masked(32, 0xFF0000, 0x1FF00, 0xFF),
            "alpha on a colour" => Masked(32, 0xFF0000, 0xFF00, 0xFF, 0xFF800000),
            "colour past a palette of 8 bits" => Of(8).Values(0, 1, 2, 5, 4, 4).Build(),
            "colour past a palette of 4 bits" => Of(4).Values(0, 1, 2, 6, 4, 4).Build(),
            "colour past a palette of 1 bit" => new TestBmpBuilder(3, 2, 1).Palette(FiveColours[..1]).Values(0, 0, 1, 0, 0, 0).Build(),
            "no palette in an old header" => new TestBmpBuilder(3, 2, 8).Header(12).Values(new uint[6]).Build(),
            "colour past the palette in a run of 8 bits" => Runs(8, 3, 5),
            "colour past the palette in a run of 4 bits" => Runs(4, 3, 0x26),
            "colour past the palette, absolute" => Runs(8, 0, 3, 1, 7, 1, 0),
            "run past the row" => Runs(8, 4, 1, 0, 1),
            "pixels past the row" => Runs(8, 0, 4, 1, 1, 1, 1, 0, 1),
            "delta past the row" => Runs(8, 0, 2, 4, 0, 0, 1),
            "delta past the last row" => Runs(8, 0, 2, 0, 2, 0, 1),
            "run lengths cut" => Runs(8, 3, 1, 0, 0, 2, 1),
            "run lengths cut in a code" => Runs(8, 3, 1, 0),
            "run lengths cut in a delta" => Runs(8, 0, 2, 1),
            _ => Runs(8, 0, 3, 1),
        };

        Assert.Equal($"{Damaged}{problem}.", Assert.Throws<InvalidDataException>(() => BmpImage.Read(file)).Message);
    }

    [Fact]
    public void WhatIsntReadHasItsMessage()
    {
        TestBmpBuilder Of(int bits) => new TestBmpBuilder(3, 2, bits).Values(new uint[6]);

        AssertRefused("The BMP has a header of 64 bytes, which the library doesn't read.", Of(8).Header(64));
        AssertRefused("The BMP has 2 bits a pixel, which the library doesn't read.", Of(2));
        AssertRefused("The BMP has 64 bits a pixel, which the library doesn't read.", Of(64));
        AssertRefused("The BMP holds JPEG data, which the library doesn't read.", new TestBmpBuilder(3, 2, 0).Compression(4).Data(1));
        AssertRefused("The BMP holds PNG data, which the library doesn't read.", new TestBmpBuilder(3, 2, 0).Compression(5).Data(1));
        AssertRefused("The BMP has compression 6, which the library doesn't read.", Of(32).Compression(6));

        static void AssertRefused(string message, TestBmpBuilder builder) =>
            Assert.Equal(message, Assert.Throws<NotSupportedException>(() => BmpImage.Read(builder.Build())).Message);
    }

    [Fact]
    public void TheLimitIsWorkedOutFromTheHeader()
    {
        var over = new TestBmpBuilder(9_459, 9_460, 24).Data(1, 2, 3).Build();
        var most = new TestBmpBuilder(5_000, int.MinValue, 24).Data(1, 2, 3).Build();
        var alpha = new TestBmpBuilder(8_193, 8_192, 32).Header(56).Masks(BlueFirst).Data(1, 2, 3).Build();
        var runs = new TestBmpBuilder(16_384, 16_384, 8).Palette(FiveColours).Compression(1).Data(0, 1).Build();

        Assert.Equal(TooLarge("268,446,420"), Assert.Throws<NotSupportedException>(() => BmpImage.Read(over)).Message);
        Assert.Throws<NotSupportedException>(() => BmpImage.Read(most));
        Assert.Equal(TooLarge("268,468,224"), Assert.Throws<NotSupportedException>(() => BmpImage.Read(alpha)).Message);
        var (colour, mask) = BmpImage.Read(runs).Decode();
        Assert.Equal(268_435_456, colour.Length);
        Assert.False(colour.AsSpan().ContainsAnyExcept((byte)0));
        Assert.Null(mask);

        static string TooLarge(string bytes) => $"The BMP takes {bytes} bytes decoded, more than the 268,435,456 the library decodes.";
    }

    [Fact]
    public void AHugeHeaderAllocatesNothing()
    {
        var runs = new TestBmpBuilder(16_384, 16_384, 8).Palette(FiveColours).Compression(1).Data(0, 1).Build();
        var cut = new TestBmpBuilder(9_000, 9_000, 24).Data(1, 2, 3).Build();
        var over = new TestBmpBuilder(int.MaxValue, int.MaxValue, 32).Data(1, 2, 3).Build();
        var before = GC.GetAllocatedBytesForCurrentThread();

        _ = BmpImage.Read(runs);
        Assert.Throws<InvalidDataException>(() => BmpImage.Read(cut));
        Assert.Throws<NotSupportedException>(() => BmpImage.Read(over));

        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 1 << 20);
    }

    // The bits after a row's last pixel are 1 in the files, and 0 in the PDF.
    [Fact]
    public void ItIsWrittenAsItIsStored()
    {
        const string Entries = "/Type /XObject /Subtype /Image /Width 3 /Height 2 /ColorSpace";
        const string Palette = "3 <FF000000A028141EC8FAFBFC>";
        foreach (var (bits, colours, data, expected) in new[]
        {
            (1, 2, new byte[] { 0x7F, 0xFF, 0xFF, 0xFF, 0xBF, 0xFF, 0xFF, 0xFF }, new byte[] { 0xA0, 0x60 }),
            (4, 4, [0x01, 0x2F, 0xFF, 0xFF, 0x32, 0x1F, 0xFF, 0xFF], [0x32, 0x10, 0x01, 0x20]),
            (8, 4, [0, 1, 2, 0xFF, 3, 2, 1, 0xFF], [3, 2, 1, 0, 1, 2]),
        })
        {
            var streams = BmpImage.Read(new TestBmpBuilder(3, 2, bits).Palette(FiveColours[..colours]).Data(data).Build()).AsItIs(null);

            var palette = colours == 4 ? Palette : "1 <FF000000A028>";
            Assert.Equal($"<<{Entries} [/Indexed /DeviceRGB {palette}] /BitsPerComponent {bits}>>", Serialized.Of(streams.Colours.Dictionary));
            Assert.Equal(expected, streams.Colours.Data.ToArray());
            Assert.Null(streams.Mask);
        }

        var profile = new PdfReference(7);
        uint[] pixels = [0x010203, 0x040506, 0x070809, 0x0A0B0C, 0x0D0E0F, 0x101112];
        var rgb = BmpImage.Read(new TestBmpBuilder(3, 2, 24).Header(124).Values(pixels).Profile(TestProfiles.DisplayP3V2).Build());
        var indexed = BmpImage.Read(
            new TestBmpBuilder(3, 2, 8).Header(124).Palette(FiveColours[..4]).Values(3, 2, 1, 0, 1, 2).Profile(TestProfiles.DisplayP3V2).Build());

        Assert.Equal($"<<{Entries} /DeviceRGB /BitsPerComponent 8>>", Serialized.Of(rgb.AsItIs(null).Colours.Dictionary));
        Assert.Equal(Enumerable.Range(1, 18).Select(value => (byte)value), rgb.AsItIs(null).Colours.Data.ToArray());
        Assert.Equal($"<<{Entries} [/ICCBased 7 0 R] /BitsPerComponent 8>>", Serialized.Of(rgb.AsItIs(profile).Colours.Dictionary));
        Assert.Equal(
            $"<<{Entries} [/Indexed [/ICCBased 7 0 R] {Palette}] /BitsPerComponent 8>>",
            Serialized.Of(indexed.AsItIs(profile).Colours.Dictionary));
    }

    [Fact]
    public void ItCopiesWhatItNeeds()
    {
        var indices = Random(19 * 13, 5);
        byte[] runs = TestBmpBuilder.RunLengths(8, 19, [.. indices.Select(value => (byte)value)], absolute: true);
        foreach (var file in new[]
        {
            new TestBmpBuilder(19, 13, 8).Palette(FiveColours).Values(indices).Build(),
            new TestBmpBuilder(19, 13, 8).Palette(FiveColours).Compression(1).Data(runs).Build(),
            new TestBmpBuilder(19, 13, 24).Header(124).Values(Random(19 * 13, 0x1000000)).Profile(TestProfiles.DisplayP3V2).Build(),
        })
        {
            var image = BmpImage.Read(file);
            var (colour, palette, profile) = (image.Decode().Colour, image.Layout.Palette.ToArray(), image.Profile?.Bytes.ToArray());

            Array.Clear(file);

            Assert.Equal(colour, image.Decode().Colour);
            Assert.Equal(palette, image.Layout.Palette.ToArray());
            Assert.Equal(profile, image.Profile?.Bytes.ToArray());
        }
    }

    [Theory]
    [InlineData("palette")]
    [InlineData("RGB")]
    [InlineData("RGB with alpha")]
    public void ItScalesAsAPngDoes(string kind)
    {
        var pixels = Random(24 * 18, kind == "palette" ? 5 : uint.MaxValue);
        ushort[] Channels(params int[] shifts) => [.. pixels.SelectMany(pixel => shifts.Select(shift => (ushort)((pixel >> shift) & 0xFF)))];
        var (bmp, png) = kind switch
        {
            "palette" => (
                new TestBmpBuilder(24, 18, 8).Palette(FiveColours),
                new TestPngBuilder(24, 18, 3, 8).Palette(FiveColours).Pixels([.. pixels.Select(pixel => (ushort)pixel)])),
            "RGB" => (new TestBmpBuilder(24, 18, 24), new TestPngBuilder(24, 18, 2, 8).Pixels(Channels(16, 8, 0))),
            _ => (
                new TestBmpBuilder(24, 18, 32).Header(56).Masks(BlueFirst),
                new TestPngBuilder(24, 18, 6, 8).Pixels(Channels(16, 8, 0, 24))),
        };

        var expected = PngImage.Read(png.Build()).Downsampled(12, 9, 85, null, out _)!;
        var scaled = BmpImage.Read(bmp.Values(pixels).Build()).Downsampled(12, 9, 85, null, out var problem)!;

        Assert.Null(problem);
        Assert.Equal(Serialized.Of(expected.Colours.Dictionary), Serialized.Of(scaled.Colours.Dictionary));
        Assert.Equal(expected.Colours.Data.ToArray(), scaled.Colours.Data.ToArray());
        Assert.Equal(kind == "RGB with alpha", scaled.Mask is not null);
        Assert.Equal(expected.Mask?.Data.ToArray(), scaled.Mask?.Data.ToArray());
    }

    private static Dictionary<string, Func<byte[]>> MakeKinds()
    {
        const int Width = 19;
        const int Height = 13;
        const int Count = Width * Height;
        var kinds = new Dictionary<string, Func<byte[]>>();
        foreach (var file in new[] { "texture-1-bit.bmp", "texture-grey.bmp", "texture-palette.bmp", "texture-rgb.bmp", "texture-32-bit.bmp" })
        {
            kinds.Add(file, () => TestImages.Bytes(file));
        }

        TestBmpBuilder Of(int bits) => new(Width, Height, bits);
        TestBmpBuilder Five() => Of(8).Palette(FiveColours).Values(Random(Count, 5));
        foreach (var bits in new[] { 1, 4, 8 })
        {
            foreach (var header in new[] { 12, 40, 52, 56, 108, 124 })
            {
                kinds.Add($"{bits} bits, header of {header}", () => Of(bits).Header(header).Palette(Colours(1 << bits)).Values(Random(Count, 1u << bits)).Build());
            }
        }

        foreach (var header in new[] { 12, 40, 124 })
        {
            kinds.Add($"24 bits, header of {header}", () => Of(24).Header(header).Values(Random(Count, 0x1000000)).Build());
        }

        foreach (var header in new[] { 56, 108, 124 })
        {
            kinds.Add($"32 bits with alpha, header of {header}", () => Of(32).Header(header).Masks(BlueFirst).Values(Random(Count, uint.MaxValue)).Build());
        }

        kinds.Add("5 colours", () => Five().Build());
        kinds.Add("24 bits, a palette to skip", () => Of(24).Palette(FiveColours).Values(Random(Count, 0x1000000)).Build());
        kinds.Add("32 bits", () => Of(32).Values(Random(Count, uint.MaxValue)).Build());
        kinds.Add("32 bits with alpha, red first", () => Of(32).Header(124).Masks(RedFirst).Values(Random(Count, uint.MaxValue)).Build());
        kinds.Add("rows from the top", () => Five().TopDown().Build());
        kinds.Add("a gap before the pixels", () => Five().Gap(7).Build());
        kinds.Add("an offset of 0", () => Five().Offset(0).Build());
        kinds.Add("no padding at the end", () => Five().Build()[..^1]);
        kinds.Add("RLE8, runs", () => Runs(8, absolute: false));
        kinds.Add("RLE8, absolute", () => Runs(8, absolute: true));
        kinds.Add("RLE4, runs", () => Runs(4, absolute: false));
        kinds.Add("RLE4, absolute in even counts", () => Runs(4, absolute: true));
        return kinds;

        byte[] Runs(int bits, bool absolute)
        {
            // Rows of runs, and rows of noise.
            var noise = Random(Count, 5);
            byte[] indices = [.. Enumerable.Range(0, Count).Select(i => i / Width % 2 == 0 ? (byte)(((i % Width / 4) + (i / Width)) % 5) : (byte)noise[i])];
            return Of(bits).Palette(FiveColours).Compression(bits == 8 ? 1u : 2u)
                .Data(TestBmpBuilder.RunLengths(bits, Width, indices, absolute, even: bits == 4)).Build();
        }
    }

    // Each pixel's index, whatever the depth.
    private static byte[] Indices(BmpImage image)
    {
        var (layout, colour) = (image.Layout, image.Decode().Colour);
        var indices = new byte[layout.Width * layout.Height];
        for (var i = 0; i < indices.Length; i++)
        {
            var bit = i % layout.Width * layout.BitDepth;
            indices[i] = (byte)((colour[(i / layout.Width * layout.RowBytes) + (bit / 8)] >> (8 - layout.BitDepth - (bit % 8))) & ((1 << layout.BitDepth) - 1));
        }

        return indices;
    }

    private static byte[] Bytes((byte R, byte G, byte B)[] colours) => [.. colours.SelectMany(colour => new[] { colour.R, colour.G, colour.B })];

    private static (byte R, byte G, byte B)[] Colours(int count) =>
        [.. Random(count, 0x1000000).Select(value => ((byte)(value >> 16), (byte)(value >> 8), (byte)value))];

    private static uint[] Random(int count, uint top)
    {
        var random = new Random(252);
        return [.. Enumerable.Range(0, count).Select(_ => (uint)random.NextInt64(top))];
    }
}
