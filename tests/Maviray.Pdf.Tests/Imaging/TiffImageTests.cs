using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Validation;
using Maviray.Pdf.Tests.Writer;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// A TIFF page's pixels and what is written of them (P4 image formats spec, IF-03, TF-01 to TF-03), against the samples that
/// the files are built from, and against Pillow.
/// </summary>
public sealed class TiffImageTests
{
    private const int White = 0;
    private const int Black = 1;
    private const int Rgb = 2;
    private const int Palette = 3;
    private const int Cmyk = 5;

    // The fields that the builder doesn't write, or that are given another value.
    private const int Orientation = 274;
    private const int SamplesPerPixel = 277;
    private const int XResolution = 282;
    private const int YResolution = 283;
    private const int T4Options = 292;
    private const int Predictor = 317;
    private const int ColorMap = 320;
    private const int IccProfile = 34675;

    // What Pillow 12.1.1 and 13.0.0 read as TIFF 6.0 has it. The plan lists where they don't, and TiffKinds has every kind.
    private static readonly Dictionary<string, Func<byte[]>> Files = MakeFiles();

    // Pages that differ in one thing, while their strips hold the same bytes. Two fields can't differ alone: planes make more
    // strips, and a page in one tile of its own size is the same picture as in one strip.
    private static readonly Dictionary<string, (byte[] One, byte[] Other)> Pairs = MakePairs();

    public static TheoryData<int, int> Colours => DataOf(TiffKinds.Colours);

    // A palette's colours can't be multiplied by an alpha.
    public static TheoryData<string> FileNames => [.. Files.Keys];

    public static TheoryData<string> PairNames => [.. Pairs.Keys];

    [Theory]
    [MemberData(nameof(Colours))]
    public void EachKindGivesItsPixels(int photometric, int bits)
    {
        foreach (var (name, file, layout, colour, mask) in TiffKinds.All(photometric, bits))
        {
            var image = TiffImage.Read(file());
            var (colours, alphas) = image.Decode();
            if (alphas is not null)
            {
                TiffKinds.ClearHidden(layout, colours, alphas);
            }

            Assert.True(colour.AsSpan().SequenceEqual(colours), $"The colours differ: {name}");
            Assert.True(mask is null ? alphas is null : mask.AsSpan().SequenceEqual(alphas), $"The alphas differ: {name}");
            Assert.True(layout.Palette.Span.SequenceEqual(image.Layout.Palette.Span), $"The palettes differ: {name}");
            Assert.True(layout with { Palette = default } == image.Layout with { Palette = default }, $"{image.Layout}: {name}");
        }
    }

    // Under 8 bits, a tile's first and last pixels can share a byte with those of the tiles beside it.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    public void TilesOfAnyWidthFitTogether(int bits)
    {
        var random = new Random(253);
        int[] samples = [.. Enumerable.Range(0, 47 * 5).Select(_ => random.Next(1 << bits))];
        foreach (var photometric in new[] { White, Black })
        {
            TestTiffBuilder Page() => new TestTiffBuilder().Page(47, 5, bits, photometric, samples);
            var inOneStrip = TiffImage.Read(Page().Build()).Decode().Colour;

            for (var width = 1; width <= 49; width++)
            {
                Assert.Equal(inOneStrip, TiffImage.Read(Page().Tiles(width, 3).Build()).Decode().Colour);
            }
        }
    }

    [Theory]
    [MemberData(nameof(FileNames))]
    public void EachFileMatchesPillow(string name)
    {
        var file = Files[name]();
        var expected = Pillow.ReadPage(GeneratedFiles.SaveAs(file, $"-{Path.GetFileNameWithoutExtension(name).Replace(' ', '-')}.tif"), 1);

        var pixels = PixelsAsPillowHasThem(TiffImage.Read(file));

        Assert.Equal((expected.Mode, expected.Width, expected.Height), (pixels.Mode, pixels.Width, pixels.Height));
        var written = expected.Mode.EndsWith('A')
            ? DecodedPixels.WithHiddenColours(expected.Samples, expected.Width, expected.Mode.Length - 1)
            : expected.Samples;
        Assert.Equal(written, pixels.Samples);
    }

    // To the nearest, and no more than full: a colour can't be brighter than its alpha, but a file can say so.
    [Fact]
    public void AMultipliedAlphaIsDividedOut()
    {
        int[] samples = [.. Enumerable.Range(0, 65_536).SelectMany(i => new[] { i % 256, i / 256 })];
        var pairs = TiffImage.Read(new TestTiffBuilder().Page(256, 256, 8, Black, samples).Extra(TiffKinds.Associated).Build());

        var (colour, mask) = pairs.Decode();

        for (var i = 0; i < colour.Length; i++)
        {
            // The first row is transparent, and takes its colours from the second (TransparentPixelsTakeTheNearestColour).
            var (stored, alpha) = (i % 256, i / 256);
            var expected = (int)Math.Min(255, Math.Floor((stored * 255m / Math.Max(1, alpha)) + 0.5m));
            Assert.True(expected == colour[i], $"{stored} at alpha {alpha} came out as {colour[i]}, not {expected}.");
            Assert.Equal(alpha, mask![i]);
        }

        foreach (var (stored, alpha, expected) in new[]
        {
            (0, 0, 0), (65_535, 0, 0), (0, 1, 0), (1, 1, 65_535), (2, 1, 65_535), (65_535, 1, 65_535), (1, 65_534, 1), (32_767, 65_534, 32_768),
            (65_534, 65_534, 65_535), (65_533, 65_534, 65_534), (1, 2, 32_768), (1, 3, 21_845), (65_535, 65_535, 65_535), (12_345, 65_535, 12_345),
        })
        {
            // A second pixel that is transparent, so that the alphas are kept. It takes the first one's colour.
            var image = TiffImage.Read(new TestTiffBuilder(true).Page(2, 1, 16, Black, stored, alpha, 0, 0).Extra(TiffKinds.Associated).Build());

            var (high, low) = ((byte)(expected >> 8), (byte)expected);
            Assert.Equal([high, low, high, low], image.Decode().Colour);
        }
    }

    // Viewers scale the colours apart from the mask, so black under an alpha of 0, which most files have there, would darken the
    // edge of what is visible. Multiplied by that alpha, a colour is lost anyway.
    [Theory]
    [MemberData(nameof(Colours))]
    public void TransparentPixelsTakeTheNearestColour(int photometric, int bits)
    {
        const int Width = 37;
        const int Height = 23;
        var (top, channels) = ((1 << bits) - 1, photometric switch { Rgb => 3, Cmyk => 4, _ => 1 });
        foreach (var extra in photometric == Palette ? [TiffKinds.Unassociated] : new[] { TiffKinds.Associated, TiffKinds.Unassociated })
        {
            var random = new Random(bits);
            int[] samples = [.. Enumerable.Range(0, Width * Height).SelectMany(_ =>
            {
                var alpha = random.Next(6) == 0 ? random.Next(1, top + 1) : 0;
                return Enumerable.Range(0, channels).Select(_ => random.Next(top + 1)).Append(alpha);
            })];
            var file = new TestTiffBuilder().Page(Width, Height, bits, photometric, samples).Extra(extra);
            _ = photometric == Palette ? file.Field(ColorMap, 3, new long[3 << bits]) : file;

            var image = TiffImage.Read(file.Build());
            var (colours, alphas) = image.Decode();

            var pixels = TiffKinds.Pixels(image.Layout, colours);
            var visible = Enumerable.Range(0, Width * Height).Where(i => alphas![i * (bits == 16 ? 2 : 1)] != 0
                || (bits == 16 && alphas[(2 * i) + 1] != 0)).ToList();
            Assert.InRange(visible.Count, 1, Width * Height / 2);
            for (var i = 0; i < pixels.Length; i++)
            {
                var nearest = visible.Min(other => Distance(i, other));
                Assert.Contains(pixels[i], visible.Where(other => Distance(i, other) == nearest).Select(other => pixels[other]));
            }
        }

        static int Distance(int one, int other)
        {
            var (across, down) = (Math.Abs((one % Width) - (other % Width)), Math.Abs((one / Width) - (other / Width)));
            return (3 * Math.Max(across, down)) + Math.Min(across, down);
        }
    }

    // A logo of one colour, its edge half transparent, on transparent black, as design programs write it.
    [Fact]
    public void AMultipliedAlphaLeavesNoFringe()
    {
        int[] solid = [200, 30, 60, 255];
        int[] edge = [100, 15, 30, 128];
        int[] nothing = [0, 0, 0, 0];
        var samples = Enumerable.Range(0, 16 * 16).SelectMany(i => (i % 16) switch { < 7 => solid, 7 => edge, _ => nothing }).ToArray();
        var image = TiffImage.Read(new TestTiffBuilder().Page(16, 16, 8, Rgb, samples).Extra(TiffKinds.Associated).Build());

        var scaled = image.Downsampled(5, 5, 85, null, out _)!;

        foreach (var (colour, mask) in new[] { image.Decode(), (scaled.Colours.Data.ToArray(), scaled.Mask!.Data.ToArray()) })
        {
            for (var i = 0; i < mask!.Length; i++)
            {
                // Under the transparent pixels too: a viewer mixes their colours into those beside them.
                Assert.InRange(colour[3 * i], 199, 200);
                Assert.InRange(colour[(3 * i) + 1], 30, 30);
                Assert.InRange(colour[(3 * i) + 2], 60, 60);
            }

            Assert.Contains(mask, alpha => alpha is > 0 and < 255);
            Assert.Contains((byte)0, mask);
        }
    }

    [Fact]
    public void ExtraChannelsAreDropped()
    {
        TestTiffBuilder Of(params int[] samples) => new TestTiffBuilder().Page(2, 1, 8, Rgb, samples);
        foreach (var planes in new[] { false, true })
        {
            (byte[] Colour, byte[]? Mask) Read(TestTiffBuilder file) => TiffImage.Read((planes ? file.Planes() : file).Build()).Decode();

            var spot = Read(Of(1, 2, 3, 99, 4, 5, 6, 98).Extra(TiffKinds.Other));
            var spotThenAlpha = Read(Of(1, 2, 3, 99, 7, 4, 5, 6, 98, 8).Extra(TiffKinds.Other, TiffKinds.Unassociated));
            var twoAlphas = Read(Of(1, 2, 3, 7, 97, 4, 5, 6, 8, 96).Extra(TiffKinds.Unassociated, TiffKinds.Unassociated));
            var alphaAndMore = Read(Of(1, 2, 3, 7, 97, 4, 5, 6, 8, 96).Extra(TiffKinds.Unassociated));
            var unlisted = Read(Of(1, 2, 3, 99, 4, 5, 6, 98));

            Assert.All([spot, spotThenAlpha, twoAlphas, alphaAndMore, unlisted], read => Assert.Equal([1, 2, 3, 4, 5, 6], read.Colour));
            Assert.All([spot, unlisted], read => Assert.Null(read.Mask));
            Assert.All([spotThenAlpha, twoAlphas, alphaAndMore], read => Assert.Equal([7, 8], read.Mask!));
        }
    }

    // The tiles' padding isn't full, and doesn't count.
    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(8)]
    [InlineData(16)]
    public void OnlyTransparencyInUseMakesAMask(int bits)
    {
        const int Width = 19;
        const int Height = 9;
        var top = (1 << bits) - 1;
        foreach (var kind in new[] { TiffKinds.Associated, TiffKinds.Unassociated })
        {
            foreach (var planes in new[] { false, true })
            {
                TiffImage Read(int last)
                {
                    int[] samples = [.. Enumerable.Range(0, Width * Height).SelectMany(i => new[] { i & 1, i == (Width * Height) - 1 ? last : top })];
                    var file = new TestTiffBuilder().Page(Width, Height, bits, Black, samples).Extra(kind).Tiles(16, 16);
                    return TiffImage.Read((planes ? file.Planes() : file).Build());
                }

                var (full, almost) = (Read(top), Read(top - 1));

                Assert.False(full.HasSoftMask);
                Assert.Null(full.Decode().Mask);
                Assert.True(almost.HasSoftMask);
                Assert.Equal(bits == 16 ? 16 : 8, almost.Layout.MaskBits);
                Assert.NotNull(almost.Decode().Mask);
            }
        }
    }

    [Fact]
    public void APalettesColoursAreRead()
    {
        TestTiffBuilder Of(int bits, int[] samples, params long[] map) =>
            new TestTiffBuilder().Page(2, 1, bits, Palette, samples).Field(ColorMap, 3, map);

        var deep = TiffImage.Read(Of(1, [0, 1], 0x1234, 0xFFFF, 0x00FF, 0x5678, 0, 0x9ABC).Build());
        var shallow = TiffImage.Read(Of(1, [0, 1], 0x12, 0xFF, 0, 0x56, 0, 0x9A).Build());
        var isLong = TiffImage.Read(Of(4, [0, 15], [.. Enumerable.Range(0, 768).Select(value => value * 0x40L)]).Build());
        var fullAlpha = TiffImage.Read(Of(1, [0, 1, 1, 1], 0x1234, 0xFFFF, 0x00FF, 0x5678, 0, 0x9ABC).Extra(TiffKinds.Unassociated).Build());
        var alpha = TiffImage.Read(Of(4, [3, 15, 2, 5], new long[48]).Extra(TiffKinds.Unassociated).Build());

        Assert.Equal([0x12, 0, 0, 0xFF, 0x56, 0x9A], deep.Layout.Palette.ToArray());
        Assert.Equal([0x12, 0, 0, 0xFF, 0x56, 0x9A], shallow.Layout.Palette.ToArray());
        Assert.Equal(48, isLong.Layout.Palette.Length);
        Assert.Equal([0, 0x40, 0x80, 0, 0x40, 0x80], isLong.Layout.Palette.ToArray()[..6]);
        Assert.Equal([3, 0x43, 0x83], isLong.Layout.Palette.ToArray()[^3..]);
        Assert.Equal(2, deep.Layout.Palette.Length / 3);
        Assert.False(fullAlpha.HasSoftMask);
        Assert.Equal(new SampleLayout(2, 1, 1, 1, 0, default), fullAlpha.Layout with { Palette = default });
        Assert.Equal([255, 85], alpha.Decode().Mask!);
        Assert.Equal([0x32], alpha.Decode().Colour);
    }

    [Fact]
    public void ItIsWrittenAsItIsStored()
    {
        const string Entries = "/Type /XObject /Subtype /Image /Width 2 /Height 2 /ColorSpace";
        long[] map = [0xFF00, 0, 0x1400, 0xFA00, 0, 0xA000, 0x1E00, 0xFB00, 0, 0x2800, 0xC800, 0xFC00];
        const string Colours = "3 <FF000000A028141EC8FAFBFC>";
        foreach (var (file, space, bits, expected) in new (TestTiffBuilder, string, int, byte[])[]
        {
            (new TestTiffBuilder().Page(2, 2, 1, White, 1, 0, 0, 1), "/DeviceGray", 1, [0x40, 0x80]),
            (new TestTiffBuilder().Page(2, 2, 4, Black, 1, 2, 3, 4), "/DeviceGray", 4, [0x12, 0x34]),
            (new TestTiffBuilder().Page(2, 2, 16, Black, 0x102, 0x304, 0x506, 0x708), "/DeviceGray", 16, [1, 2, 3, 4, 5, 6, 7, 8]),
            (new TestTiffBuilder().Page(2, 2, 2, Palette, 0, 1, 2, 3).Field(ColorMap, 3, map), $"[/Indexed /DeviceRGB {Colours}]", 2, [0x10, 0xB0]),
            (new TestTiffBuilder().Page(2, 2, 8, Rgb, [.. Enumerable.Range(1, 12)]), "/DeviceRGB", 8, UpTo(12)),
            (new TestTiffBuilder().Page(2, 2, 8, Cmyk, [.. Enumerable.Range(1, 16)]), "/DeviceCMYK", 8, UpTo(16)),
        })
        {
            var streams = TiffImage.Read(file.Build()).AsItIs(null);

            Assert.Equal($"<<{Entries} {space} /BitsPerComponent {bits}>>", Serialized.Of(streams.Colours.Dictionary));
            Assert.Equal(expected, streams.Colours.Data.ToArray());
            Assert.Null(streams.Mask);
        }

        var inks = new TestTiffBuilder().Page(2, 2, 16, Cmyk, [.. Enumerable.Range(1, 20)]).Extra(TiffKinds.Unassociated);
        var transparent = TiffImage.Read(inks.Build()).AsItIs(null);
        var profiled = TiffImage.Read(new TestTiffBuilder().Page(2, 2, 8, Cmyk, new int[16]).Bytes(IccProfile, TestProfiles.Cmyk).Build());

        Assert.Equal($"<<{Entries} /DeviceCMYK /BitsPerComponent 16>>", Serialized.Of(transparent.Colours.Dictionary));
        Assert.Equal($"<<{Entries} /DeviceGray /BitsPerComponent 16>>", Serialized.Of(transparent.Mask!.Dictionary));
        Assert.Equal([0, 5, 0, 10, 0, 15, 0, 20], transparent.Mask.Data.ToArray());
        Assert.True(profiled.IsCmyk);
        Assert.Equal(TestProfiles.Cmyk, profiled.Profile!.Bytes.ToArray());
        Assert.Equal($"<<{Entries} [/ICCBased 7 0 R] /BitsPerComponent 8>>", Serialized.Of(profiled.AsItIs(new PdfReference(7)).Colours.Dictionary));
    }

    // The images as they come out of the PDF, by poppler's reader, are those that go in.
    [Fact]
    public void ThePdfHoldsItsPixels()
    {
        string[] names = ["texture-lzw.tif", "texture-packbits.tif", "texture-cmyk.tif", "white as 0, 1 bit"];
        var path = GeneratedFiles.Save(Document.Create(document => document.Page(page => page.Content().Column(column =>
        {
            foreach (var name in names)
            {
                column.Item().Width(61).Image(Files[name]());
            }
        }))).ToBytes());

        Qpdf.CheckStructure(path);
        Assert.Equal(["rgb", "index", "cmyk", "gray"], Poppler.ListImages(path).Select(image => image.Color));
        foreach (var (name, saved) in names.Zip(Poppler.SaveImages(path)))
        {
            var expected = PixelsAsPillowHasThem(TiffImage.Read(Files[name]()));
            var read = Pillow.ReadPage(saved, 1);

            Assert.Equal((expected.Mode, expected.Width, expected.Height), (read.Mode, read.Width, read.Height));
            Assert.Equal(expected.Samples, read.Samples);
        }
    }

    [Theory]
    [InlineData("grey at 1 bit", 1, Black, 0)]
    [InlineData("grey at 16 bits", 16, Black, 0)]
    [InlineData("a palette", 8, Palette, 3)]
    [InlineData("RGB with alpha", 8, Rgb, 6)]
    public void ItScalesAsAPngDoes(string kind, int bits, int photometric, int pngType)
    {
        const int Size = 24;
        var random = new Random(253);
        var samples = Enumerable.Range(0, Size * Size * (pngType == 6 ? 4 : 1)).Select(_ => random.Next(pngType == 3 ? 5 : 1 << bits)).ToArray();
        (byte R, byte G, byte B)[] colours = [(255, 0, 0), (0, 160, 40), (20, 30, 200), (250, 251, 252), (9, 8, 7)];
        var png = new TestPngBuilder(Size, Size, pngType, bits).Pixels([.. samples.Select(sample => (ushort)sample)]);
        var tiff = new TestTiffBuilder().Page(Size, Size, bits, photometric, samples);
        if (pngType == 3)
        {
            var map = new long[768];
            for (var i = 0; i < colours.Length; i++)
            {
                (map[i], map[256 + i], map[512 + i]) = (colours[i].R * 257, colours[i].G * 257, colours[i].B * 257);
            }

            (png, tiff) = (png.Palette(colours), tiff.Field(ColorMap, 3, map));
        }

        var expected = PngImage.Read(png.Build()).Downsampled(10, 7, 85, null, out _)!;
        var file = (pngType == 6 ? tiff.Extra(TiffKinds.Unassociated) : tiff).Build();
        var scaled = TiffImage.Read(file).Downsampled(10, 7, 85, null, out var problem)!;

        Assert.Null(problem);
        Assert.True(Serialized.Of(expected.Colours.Dictionary) == Serialized.Of(scaled.Colours.Dictionary), kind);
        Assert.Equal(expected.Colours.Data.ToArray(), scaled.Colours.Data.ToArray());
        Assert.Equal(expected.Mask?.Data.ToArray(), scaled.Mask?.Data.ToArray());
    }

    // No PNG has inks, so each is compared with a grey page of its own.
    [Fact]
    public void InksScaleOneByOne()
    {
        const int Size = 24;
        var random = new Random(5);
        var samples = Enumerable.Range(0, Size * Size * 4).Select(_ => random.Next(256)).ToArray();

        var scaled = TiffImage.Read(new TestTiffBuilder().Page(Size, Size, 8, Cmyk, samples).Build()).Downsampled(10, 7, 85, null, out var problem)!;

        Assert.Null(problem);
        Assert.Contains("/ColorSpace /DeviceCMYK /BitsPerComponent 8", Serialized.Of(scaled.Colours.Dictionary), StringComparison.Ordinal);
        for (var ink = 0; ink < 4; ink++)
        {
            var grey = TiffImage.Read(new TestTiffBuilder().Page(Size, Size, 8, Black, [.. samples.Where((_, i) => i % 4 == ink)]).Build());

            Assert.Equal(
                grey.Downsampled(10, 7, 85, null, out _)!.Colours.Data.ToArray(),
                scaled.Colours.Data.ToArray().Where((_, i) => i % 4 == ink));
        }
    }

    [Theory]
    [InlineData(PdfConformance.PdfA2b, "PDF/A-2b", "2b")]
    [InlineData(PdfConformance.PdfA3b, "PDF/A-3b", "3b")]
    public void PdfARefusesCmykWithoutAProfile(PdfConformance conformance, string name, string flavour)
    {
        TestTiffBuilder Inks() => new TestTiffBuilder().Page(8, 4, 8, Cmyk, [.. Enumerable.Range(0, 128)]);
        Document Of(params byte[][] files) => Document.Create(document =>
        {
            document.Settings(settings => settings.Conformance(conformance));
            document.Page(page => page.Content().Column(column => files.ToList().ForEach(file => column.Item().Width(48).Image(file))));
        });

        var plain = Assert.Throws<InvalidOperationException>(() => Of(Inks().Build()).ToBytes());
        var ignored = Assert.Throws<InvalidOperationException>(() => Of(Inks().Bytes(IccProfile, TestProfiles.DisplayP3V2).Build()).ToBytes());
        string[] others = ["texture-lzw.tif", "texture-packbits.tif", "texture-deflate-16.tif", "white as 0, 1 bit", "RGB with alpha, MM"];
        var path = GeneratedFiles.Save(Of([Inks().Bytes(IccProfile, TestProfiles.Cmyk).Build(), .. others.Select(file => Files[file]())]).ToBytes());

        Assert.StartsWith(
            $"{name} doesn't allow the CMYK TIFF of 8 \u00D7 4 pixels: it has no usable colour profile, "
            + "and PDF/A needs its colours to match the document's sRGB profile or a profile of their own. Convert",
            plain.Message,
            StringComparison.Ordinal);
        Assert.Contains(
            "The colour profile it carries is ignored: the profile is for RGB colours, and the image's are CMYK.",
            ignored.Message,
            StringComparison.Ordinal);
        VeraPdf.Check(path, flavour);
    }

    [Fact]
    public void TheFieldsAreItsProperties()
    {
        var image = TiffImage.Read(new TestTiffBuilder().Page(2, 1, 8, Black, 1, 2)
            .Field(Orientation, 3, 6).Field(282, 5, 300, 1).Field(283, 5, 150, 1).Bytes(IccProfile, [1, 2, 3]).Build());

        Assert.Equal(("TIFF", 2, 1, 6, false), (image.Format, image.PixelWidth, image.PixelHeight, image.Orientation, image.IsCmyk));
        Assert.Equal((300d, 150d), (image.HorizontalResolution, image.VerticalResolution));
        Assert.Null(image.Profile);
        Assert.StartsWith("the profile is damaged", image.IgnoredProfileReason, StringComparison.Ordinal);
    }

    [Fact]
    public void ItCopiesWhatItNeeds()
    {
        foreach (var file in new[]
        {
            Files["RGB with alpha, MM"](),
            Files["a palette of 4 bits in tiles"](),
            new TestTiffBuilder().Page(5, 4, 8, Rgb, [.. Enumerable.Range(0, 60)]).Strips(2).Bytes(IccProfile, TestProfiles.DisplayP3V2).Build(),
        })
        {
            var image = TiffImage.Read(file);
            var (colour, mask) = image.Decode();
            var (palette, profile) = (image.Layout.Palette.ToArray(), image.Profile?.Bytes.ToArray());

            Array.Clear(file);

            Assert.Equal(colour, image.Decode().Colour);
            Assert.Equal(mask, image.Decode().Mask);
            Assert.Equal(palette, image.Layout.Palette.ToArray());
            Assert.Equal(profile, image.Profile?.Bytes.ToArray());
        }
    }

    // Told apart by what the picture is made of (P4.13 plan, ruling 11), and not by where it is, or what else its file has.
    [Fact]
    public void PagesWithTheSameContentShareAnImage()
    {
        TestTiffBuilder Of(int photometric = Black) =>
            new TestTiffBuilder().Page(4, 4, 16, photometric, [.. Enumerable.Range(1, 16)]).Compression(5);
        var (page, other) = (Of().Build(), Of(White).Build());
        var second = new TestTiffBuilder().Page(1, 1, 8, Black, 7).Page(4, 4, 16, Black, [.. Enumerable.Range(1, 16)]).Compression(5).Build();
        var noted = Of().Bytes(305, [.. "Another program"u8, 0], 2).Build();

        var digest = TiffImage.Read(page).Digest;

        Assert.Matches("^[0-9a-f]{64}$", digest);
        Assert.Equal(digest, TiffImage.Read(second, 2).Digest);
        Assert.Equal(digest, TiffImage.Read(noted).Digest);
        Assert.NotEqual(digest, TiffImage.Read(second).Digest);
        var path = GeneratedFiles.Save(Document.Create(document => document.Page(content => content.Content().Column(column =>
        {
            foreach (var file in new[] { page, noted, other, page })
            {
                column.Item().Width(48).Image(file);
            }
        }))).ToBytes());
        Assert.Equal(2, Poppler.ListImages(path).Select(image => image.Object).Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(PairNames))]
    public void PagesThatDifferInOneThingAreToldApart(string thing)
    {
        var (one, other) = Pairs[thing];

        Assert.NotEqual(TiffImage.Read(one).Digest, TiffImage.Read(other).Digest);
    }

    private static TheoryData<int, int> DataOf(IEnumerable<(int Photometric, int Bits)> kinds)
    {
        var data = new TheoryData<int, int>();
        foreach (var (photometric, bits) in kinds)
        {
            data.Add(photometric, bits);
        }

        return data;
    }

    // The image's pixels as Pillow.ReadPage gives them: a palette's colours, fewer bits than 8 widened, and of 16 bits the high
    // bytes, but for a grey without alpha.
    private static RawImage PixelsAsPillowHasThem(DecodedImage image)
    {
        var (layout, samples) = (image.Layout, image.Samples());
        var channels = layout.Expanded.Channels;
        var colours = new ushort[channels * layout.Width];
        var alphas = new ushort[layout.MaskBits == 0 ? 0 : layout.Width];
        var mode = channels switch { 1 => "L", 3 => "RGB", _ => "CMYK" } + (alphas.Length == 0 ? "" : "A");
        var (isDeep, bytes) = (layout.BitDepth == 16, new List<byte>());
        for (var y = 0; y < layout.Height; y++)
        {
            samples.CopyRow(y, colours, alphas);
            for (var x = 0; x < layout.Width; x++)
            {
                ushort[] alpha = alphas.Length == 0 ? [] : [alphas[x]];
                foreach (var sample in (ushort[])[.. colours.AsSpan(channels * x, channels), .. alpha])
                {
                    bytes.Add((byte)(isDeep ? sample >> 8 : sample));
                    if (isDeep && mode == "L")
                    {
                        bytes.Add((byte)sample);
                    }
                }
            }
        }

        return new RawImage(isDeep && mode == "L" ? "L;16" : mode, layout.Width, layout.Height, [.. bytes]);
    }

    private static byte[] UpTo(int last) => [.. Enumerable.Range(1, last).Select(value => (byte)value)];

    private static Dictionary<string, (byte[] One, byte[] Other)> MakePairs()
    {
        var bytes = new byte[2_048];
        new Random(253).NextBytes(bytes);
        var data = TestTiffCodes.Lzw(bytes);
        TestTiffBuilder Of(
            int width = 16, int height = 16, int photometric = Black, int bits = 8, bool bigEndian = false, int strips = 1) =>
            new TestTiffBuilder(bigEndian).Page(width, height, bits, photometric).Compression(5)
                .Segments([.. Enumerable.Repeat(data, strips)]);
        TestTiffBuilder Channels(int count, params int[] extra) => Of().Field(SamplesPerPixel, 3, count).Extra(extra);
        TestTiffBuilder Packed(int width, int height, params byte[][] strips) =>
            new TestTiffBuilder().Page(width, height, 8, Black).Compression(32773).Strips(1).Segments(strips);
        TestTiffBuilder Resolution(int x, int y) => Of().Field(XResolution, 5, x, 1).Field(YResolution, 5, y, 1);
        // In one dimension, runs of 5, 1 and 2. In two, a 1 that says that the row has one dimension, and runs of 3, 3 and 2.
        TestTiffBuilder Fax(int options) => new TestTiffBuilder().Page(8, 2, 1, White).Compression(3).Field(T4Options, 4, options)
            .Segments(TestFaxEncoder.Bytes(string.Concat(Enumerable.Repeat(TestFaxEncoder.LineEnd + "11000100111", 2))));
        TestTiffBuilder Shared(int quantizer)
        {
            var jpeg = new TestJpegEncoder(8, 8, (1, 1, 1)).Quantizer(0, quantizer).Build();
            return TestTiffJpegs.Page(8, 8, Black, 1).Segments(TestTiffJpegs.WithoutTables(jpeg))
                .Bytes(TestTiffJpegs.JpegTables, TestTiffJpegs.Tables(jpeg));
        }

        TestTiffBuilder Map(int step) =>
            Of(photometric: Palette).Field(ColorMap, 3, [.. Enumerable.Range(0, 768).Select(i => (long)(i * step))]);
        var pairs = new Dictionary<string, (TestTiffBuilder One, TestTiffBuilder Other)>
        {
            ["width"] = (Of(15).Tiles(16, 16), Of(16).Tiles(16, 16)),
            ["height"] = (Of(16, 17, strips: 2).Tiles(16, 16), Of(16, 18, strips: 2).Tiles(16, 16)),
            ["depth"] = (Of(bits: 8), Of(bits: 16)),
            ["channels"] = (Channels(1), Channels(2)),
            ["colours"] = (Of(), Of(photometric: White)),
            ["the alpha's place"] = (Channels(3, 0, TiffKinds.Unassociated), Channels(3, TiffKinds.Unassociated, 0)),
            ["the alpha's kind"] = (Channels(2, TiffKinds.Unassociated), Channels(2, TiffKinds.Associated)),
            ["compression"] = (Packed(2, 1, [255, 7]), Packed(2, 1, [255, 7]).Compression(1)),
            ["predictor"] = (Of(), Of().Field(Predictor, 3, 2)),
            ["the dimensions of a fax"] = (Fax(0), Fax(1)),
            ["the tables of a JPEG"] = (Shared(3), Shared(4)),
            ["a tile's width"] = (Of().Tiles(16, 16), Of().Tiles(32, 16)),
            ["a strip's rows"] = (Of(16, 5, strips: 2).Strips(3), Of(16, 5, strips: 2).Strips(4)),
            ["byte order"] = (Of(bits: 16), Of(bits: 16, bigEndian: true)),
            ["orientation"] = (Of(), Of().Field(Orientation, 3, 6)),
            ["horizontal resolution"] = (Resolution(300, 300), Resolution(200, 300)),
            ["vertical resolution"] = (Resolution(300, 300), Resolution(300, 200)),
            ["ignored profile"] = (Of(), Of().Bytes(IccProfile, [1, 2, 3])),
            ["palette"] = (Map(80), Map(81)),
            ["profile"] = (Of(), Of().Bytes(IccProfile, TestProfiles.Grey)),
            ["data"] = (Packed(2, 1, [255, 7]), Packed(2, 1, [255, 8])),
            ["where a strip ends"] = (Packed(1, 2, [0, 0], [0, 0, 5]), Packed(1, 2, [0, 0, 0], [0, 5])),
        };
        return pairs.ToDictionary(pair => pair.Key, pair => (pair.Value.One.Build(), pair.Value.Other.Build()));
    }

    private static Dictionary<string, Func<byte[]>> MakeFiles()
    {
        const int Width = 37;
        const int Height = 23;
        var files = new Dictionary<string, Func<byte[]>>();
        string[] images =
        [
            "texture-lzw.tif", "texture-deflate-16.tif", "texture-packbits.tif", "texture-cmyk.tif", "texture-pages.tif",
            "texture-group3.tif", "texture-group4.tif",
        ];
        foreach (var name in images)
        {
            files[name] = () => TestImages.Bytes(name);
        }

        void Add(string name, bool bigEndian, int bits, int photometric, int channels, Func<TestTiffBuilder, TestTiffBuilder> change) =>
            files[name] = () =>
            {
                var random = new Random(name.Length);
                int[] samples = [.. Enumerable.Range(0, Width * Height * channels).Select(_ => random.Next(1 << bits))];
                return change(new TestTiffBuilder(bigEndian).Page(Width, Height, bits, photometric, samples)).Build();
            };
        TestTiffBuilder Map(TestTiffBuilder file, int bits) =>
            file.Field(ColorMap, 3, [.. Enumerable.Range(0, 3 << bits).Select(i => i * 7919L % 65_536)]);

        Add("white as 0, 1 bit", false, 1, White, 1, file => file.Strips(7).Compression(32773));
        Add("black as 0, 2 bits, MM", true, 2, Black, 1, file => file.Strips(5));
        Add("white as 0, 4 bits, in tiles", false, 4, White, 1, file => file.Tiles(16, 16).Compression(8));
        Add("white as 0, 8 bits", false, 8, White, 1, file => file.Compression(5, predictor: true));
        Add("grey at 16 bits, MM", true, 16, Black, 1, file => file.Strips(4).Compression(8, predictor: true));
        Add("a palette of 4 bits in tiles", false, 4, Palette, 1, file => Map(file.Tiles(32, 16).Compression(32773), 4));
        Add("a palette of 1 bit, MM", true, 1, Palette, 1, file => Map(file.Compression(5), 1));
        Add("RGB in planes, MM", true, 8, Rgb, 3, file => file.Planes().Strips(9).Compression(5));
        Add("RGB in tiles", false, 8, Rgb, 3, file => file.Tiles(16, 32).Compression(8, predictor: true));
        Add("RGB with alpha, MM", true, 8, Rgb, 4, file => file.Extra(TiffKinds.Unassociated).Compression(32773));
        Add("grey with alpha", false, 8, Black, 2, file => file.Extra(TiffKinds.Unassociated).Strips(6).Compression(5));
        Add("inks in tiles, MM", true, 8, Cmyk, 4, file => file.Tiles(16, 16).Compression(8));
        return files;
    }
}
