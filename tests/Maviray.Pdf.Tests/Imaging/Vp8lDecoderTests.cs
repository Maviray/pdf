using System.Runtime.InteropServices;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// The decoder of a WebP's lossless data (P4 image formats spec, WP-02), against the pixels that the data was written from
/// and against Pillow. Every comparison is exact, for the colours under an alpha of 0 too.
/// </summary>
public sealed class Vp8lDecoderTests
{
    // The size of most of the pictures.
    private const int Width = 23;
    private const int Height = 19;

    // The pixel of the pictures of 3 by 2 that are written by hand: red 9, green 5, blue 7.
    private const uint Plain = 0xFF090507;

    private const string EndsEarly = "its image data ends before its last pixel";
    private const string Incomplete = "one of its prefix codes isn't complete";

    // The kinds that Pillow reads as they were written: the picture's width, its pixels, and how it is written.
    private static readonly Dictionary<string, (int Width, uint[] Pixels, Func<TestVp8lWriter, TestVp8lWriter> Write)> Kinds = new()
    {
        ["no transform, opaque"] = (Width, Noise(Width * Height, opaque: true), writer => writer),
        ["no transform, alpha"] = (Width, Noise(Width * Height), writer => writer),
        ["palette of 1"] = (Width, Noise(Width * Height, 1), writer => writer.Palette()),
        ["palette of 2"] = (Width, Noise(Width * Height, 2), writer => writer.Palette()),
        ["palette of 3"] = (Width, Noise(Width * Height, 3), writer => writer.Palette()),
        ["palette of 4"] = (Width, Noise(Width * Height, 4), writer => writer.Palette()),
        ["palette of 5"] = (Width, Noise(Width * Height, 5), writer => writer.Palette()),
        ["palette of 16"] = (Width, Noise(Width * Height, 16), writer => writer.Palette()),
        ["palette of 17"] = (Width, Noise(Width * Height, 17), writer => writer.Palette()),
        ["palette of 256"] = (Width, EveryColour(256), writer => writer.Palette()),
        ["every predictor, blocks of 4"] = (71, Noise(71 * 30), writer => writer.Predict(2, EveryMode)),
        ["every predictor, blocks of 8"] = (71, Noise(71 * 70), writer => writer.Predict(3, EveryMode)),
        ["a predictor, blocks of 512"] = (Width, Noise(Width * Height), writer => writer.Predict(9, (_, _) => 11)),
        ["colour"] = (Width, Noise(Width * Height), writer => writer.Colour(2, Element)),
        ["green"] = (Width, Noise(Width * Height), writer => writer.Green()),
        ["predictor, colour, green, palette"] = InOrder("pcgi"),
        ["palette, green, colour, predictor"] = InOrder("igcp"),
        ["colour, palette, predictor, green"] = InOrder("cipg"),
        ["green, palette, predictor, colour"] = InOrder("gipc"),
        ["cache of 1 bit"] = (Width, Noise(Width * Height, 40), writer => writer.Cache(1)),
        ["cache of 6 bits"] = (Width, Noise(Width * Height, 40), writer => writer.Cache(6)),
        ["cache of 11 bits"] = (Width, Noise(Width * Height, 40), writer => writer.Cache(11)),
        ["cache, every transform"] = InOrder("ipcg") with { Write = writer => InOrder("ipcg").Write(writer).Cache(4) },
        ["cache, copies"] = (Width, SameRows(), writer => writer.Cache(1).Copies(i => i >= Width && i % 2 == 1 ? (Math.Min((Width * Height) - i, 9), 1) : null)),
        ["groups"] = (Width, Noise(Width * Height), writer => writer.Groups(2, (x, y) => (x + y) % 5)),
        ["groups with gaps"] = (Width, Noise(Width * Height), writer => writer.Groups(3, (x, _) => x > 0 ? 300 : 7)),
        ["groups of one colour"] = (Width, Striped(), writer => writer.Groups(2, (x, y) => (x + (2 * y)) % 4)),
        ["skewed codes"] = (Width, Noise(Width * Height), writer => writer.SkewedCodes()),
        ["no simple codes"] = (Width, Noise(Width * Height, 2), writer => writer.NormalCodes()),
        ["copies of 4,096"] =
            (200, Repeated(200, 200 * 100), writer => writer.Copies(i => i >= 200 ? (Math.Min((200 * 100) - i, 4_096), 1) : null)),
        ["1 by 1"] = (1, Noise(1), Everything),
        ["1 by 9"] = (1, Noise(9), Everything),
        ["9 by 1"] = (9, Noise(9), Everything),
    };

    // What the RFC says of codes that writers hardly use, on 3 by 2 pixels.
    private static readonly Dictionary<string, (TestBitWriter Data, uint Pixel)> Codes = new()
    {
        ["one symbol of length 1"] = (PutOthers(Start().PutNormalCode(Lengths(280, (5, 1)))), Plain),
        ["one symbol of length 3"] = (PutOthers(Start().PutNormalCode(Lengths(280, (5, 3)))), Plain),
        ["the same symbol twice"] = (PutOthers(Start().PutSimpleCode(5, 5)), Plain),
        ["a repeat before any length is 8"] =
            (PutOthers(Start().PutNormalCode([.. Enumerable.Repeat((16, 3u), 42), (16, 1), (18, 13)])).Put(Repeat(0b10100000, 8)), Plain),
        ["a repeat after zeros is of the last length"] =
            (PutOthers(Start().PutNormalCode([(2, 0), (0, 0), (0, 0), (16, 0), .. Zeros(274)])).Put(Repeat(0b11, 2)), Plain),
        ["a limit counts the symbols read"] =
            (PutOthers(Start().PutNormalCode([(17, 1), (1, 0), (1, 0)], limit: (2, 3))).Put(Repeat(1, 1)), Plain),
        ["a limit of the whole alphabet"] =
            (PutOthers(Start().PutNormalCode([(17, 1), (1, 0), (1, 0), .. Zeros(274)], limit: (10, 280))).Put(Repeat(1, 1)), Plain),
        ["distance code 121 is 1"] = (Copying(length: 5, distanceCode: 121), Plain),
    };

    // What is wrong with each file's data, after "The WebP is damaged: ".
    private static readonly Dictionary<string, (byte[] Data, string Problem)> Damages = new()
    {
        ["no data"] = (Small(new TestBitWriter()), EndsEarly),
        ["1 byte short"] = (Whole()[..^1], EndsEarly),
        ["2 bytes short"] = (Whole()[..^2], EndsEarly),
        ["3 bytes short"] = (Whole()[..^3], EndsEarly),
        ["8 bytes short"] = (Whole()[..^8], EndsEarly),
        ["cut in a transform"] = (new TestVp8lWriter(Width, Height, Noise(Width * Height)).Predict(2, EveryMode).Build()[..12], EndsEarly),
        ["two predictors"] =
            (new TestVp8lWriter(3, 2, Noise(6)).Predict(2, (_, _) => 1).Predict(2, (_, _) => 1).Build(), "it has two predictor transforms"),
        ["two colour transforms"] =
            (new TestVp8lWriter(3, 2, Noise(6)).Colour(2, Element).Green().Colour(2, Element).Build(), "it has two colour transforms"),
        ["two green transforms"] = (new TestVp8lWriter(3, 2, Noise(6)).Green().Green().Build(), "it has two green transforms"),
        ["two palettes"] = (new TestVp8lWriter(3, 2, Noise(6)).Palette().Palette().Build(), "it has two palette transforms"),
        ["predictor 14"] = (WithPredictor(14), "its predictor 14 isn't one of 0 to 13"),
        ["predictor 255"] = (WithPredictor(255), "its predictor 255 isn't one of 0 to 13"),
        ["a colour cache of 0 bits"] = (WithCache(0), "its colour cache has 0 bits, not 1 to 11"),
        ["a colour cache of 12 bits"] = (WithCache(12), "its colour cache has 12 bits, not 1 to 11"),
        ["a colour cache of 15 bits"] = (WithCache(15), "its colour cache has 15 bits, not 1 to 11"),
        ["a distance symbol of 40"] =
            (Small(Start().PutSimpleCode(5).PutSimpleCode(9).PutSimpleCode(7).PutSimpleCode(255).PutSimpleCode(40)), "one of its prefix codes has symbol 40 of 40"),
        ["a second distance symbol of 255"] =
            (Small(Start().PutSimpleCode(5).PutSimpleCode(9).PutSimpleCode(7).PutSimpleCode(255).PutSimpleCode(3, 255)), "one of its prefix codes has symbol 255 of 40"),
        ["a limit past the alphabet"] =
            (Small(PutOthers(Start().PutNormalCode([(1, 0), (1, 0), .. Zeros(278)], limit: (10, 281)))), "one of its prefix codes has more lengths than its 280 symbols"),
        ["a repeat past the alphabet"] =
            (Small(PutOthers(Start().PutNormalCode([(1, 0), (1, 0), .. Zeros(278)[..^1], (18, 127)]))), "one of its prefix codes has more lengths than its 280 symbols"),
        ["an empty code"] = (Small(PutOthers(Start().PutNormalCode(Zeros(280)))), Incomplete),
        ["an incomplete code"] = (Small(PutOthers(Start().PutNormalCode(Lengths(280, (5, 1), (6, 2))))), Incomplete),
        ["an over-full code"] = (Small(PutOthers(Start().PutNormalCode(Lengths(280, (5, 1), (6, 1), (7, 1))))), Incomplete),
        ["an incomplete code of lengths"] =
            (Small(PutOthers(Start().PutNormalCode([(1, 0), (1, 0), .. Zeros(278)], own: Lengths(19, (1, 3), (17, 3), (18, 3))))), Incomplete),
        ["an empty code of lengths"] = (Small(PutOthers(Start().PutNormalCode([], own: new byte[19]))), Incomplete),
        ["a copy from before the image"] =
            (Small(Copying(length: 5, distanceCode: 1)), "it copies 5 pixels from 3 back at pixel 1 of 6"),
        ["a copy past the image"] = (Small(Copying(length: 6, distanceCode: 2)), "it copies 6 pixels from 1 back at pixel 1 of 6"),
    };

    public static TheoryData<string> KindNames => [.. Kinds.Keys];

    public static TheoryData<string> CodeNames => [.. Codes.Keys];

    public static TheoryData<string> DamageNames => [.. Damages.Keys];

    /// <summary>The 60 orders of two to four transforms: the predictor, colour, green, and the palette's indices.</summary>
    public static TheoryData<string> Orders
    {
        get
        {
            string[] orders = [""];
            var all = new TheoryData<string>();
            for (var count = 1; count <= 4; count++)
            {
                orders = [.. orders.SelectMany(order => "pcgi".Except(order).Select(next => order + next))];
                all.AddRange(count > 1 ? orders : []);
            }

            return all;
        }
    }

    [Theory]
    [MemberData(nameof(KindNames))]
    public void EachKindMatchesPillow(string kind)
    {
        var (width, pixels, write) = Kinds[kind];

        AssertMatchesPillow(width, pixels, write(new TestVp8lWriter(width, pixels.Length / width, pixels)).Build(), kind);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(11)]
    [InlineData(12)]
    [InlineData(13)]
    public void EachPredictorIsRight(int mode)
    {
        var pixels = Noise(Width * Height);

        AssertSame(pixels, Decode(new TestVp8lWriter(Width, Height, pixels).Predict(2, (_, _) => mode).Build()));
    }

    [Theory]
    [MemberData(nameof(Orders))]
    public void EachOrderOfTransformsIsRight(string order)
    {
        var (width, pixels, write) = InOrder(order);

        AssertSame(pixels, Decode(write(new TestVp8lWriter(width, pixels.Length / width, pixels)).Build()));
    }

    // A copy of four pixels by each code, and a pixel of noise after it. Up to 7 rows up and 8 pixels to the right, a near code
    // reaches forward in the narrow pictures, where it counts as the pixel before.
    [Theory]
    [InlineData(17)]
    [InlineData(1)]
    [InlineData(3)]
    public void EachDistanceIsRight(int width)
    {
        const int Copied = 4;
        int[] codes = [.. Enumerable.Range(1, 122), 125, 140, .. width == 17 ? [200] : Array.Empty<int>()];
        var first = codes.Max(code => TestVp8lWriter.Distance(code, width));
        var pixels = Noise((first + (codes.Length * (Copied + 1)) + width - 1) / width * width);
        for (var i = 0; i < codes.Length; i++)
        {
            for (var (at, left) = (first + (i * (Copied + 1)), Copied); left > 0; at++, left--)
            {
                pixels[at] = pixels[at - TestVp8lWriter.Distance(codes[i], width)];
            }
        }

        var writer = new TestVp8lWriter(width, pixels.Length / width, pixels).Copies(i =>
            i >= first && (i - first) % (Copied + 1) == 0 && (i - first) / (Copied + 1) < codes.Length ? (Copied, codes[(i - first) / (Copied + 1)]) : null);

        AssertMatchesPillow(width, pixels, writer.Build(), $"{width} across");
    }

    // The largest distance code, 1,048,576, less the 120 near ones.
    [Fact]
    public void TheFarthestDistanceIsRight()
    {
        const int Farthest = 1_048_456;
        const int Copied = 9;
        var pixels = new uint[1_024 * 1_030];
        Array.Fill(pixels, Plain);
        Noise(Copied).CopyTo(pixels, 0);
        Noise(Copied).CopyTo(pixels, Farthest);

        var data = new TestVp8lWriter(1_024, 1_030, pixels).Copies(i =>
            i == Farthest ? (Copied, Farthest + 120)
            : i > Copied && i < Farthest ? (Math.Min(Farthest - i, 4_096), 121)
            : i > Farthest + Copied ? (Math.Min(pixels.Length - i, 4_096), 121)
            : null).Build();

        AssertSame(pixels, Decode(data));
    }

    // As most photos, it has over 1,048,576 pixels, which is what the decoder keeps, in rows that don't divide them evenly: so
    // a row, the source of a copy and its target each lie across the end of what is kept.
    [Fact]
    public void APictureLargerThanWhatIsKeptIsRight()
    {
        const int Kept = 1 << 20;
        const int Length = 600;
        var pixels = Noise(1_100 * 1_000);
        (int At, int Distance)[] copies = [(Kept - 100, 3_000), (Kept + 700, 900)];
        foreach (var (at, distance) in copies)
        {
            pixels.AsSpan(at - distance, Length).CopyTo(pixels.AsSpan(at));
        }

        var data = new TestVp8lWriter(1_100, 1_000, pixels)
            .Copies(i => copies.FirstOrDefault(copy => copy.At == i) is { At: > 0 } copy ? (Length, 120 + copy.Distance) : null)
            .Build();

        AssertSame(pixels, Decode(data));
    }

    // The first pixel's colour comes back at the last, from the cache, when the pixel itself isn't kept any more.
    [Fact]
    public void TheCacheHoldsAColourThatIsNotKept()
    {
        var pixels = new uint[1_100 * 1_000];
        Array.Fill(pixels, Plain);
        pixels[0] = pixels[^1] = 0xFF102030;

        var data = new TestVp8lWriter(1_100, 1_000, pixels)
            .Cache(4)
            .Copies(i => i > 1 && i < pixels.Length - 1 ? (Math.Min(pixels.Length - 1 - i, 4_096), 121) : null)
            .Build();

        AssertSame(pixels, Decode(data));
    }

    [Theory]
    [MemberData(nameof(CodeNames))]
    public void EachCodeIsReadAsTheRfcSays(string name)
    {
        var (data, pixel) = Codes[name];

        AssertMatchesPillow(3, [.. Enumerable.Repeat(pixel, 6)], Small(data), name);
    }

    // RFC 9649, section 3.5.4: such an index gives transparent black.
    [Fact]
    public void AnIndexPastThePaletteIsTransparentBlack()
    {
        var (few, many) = (Noise(3, opaque: true), Noise(17, opaque: true));
        uint[] bundled = [few[0], 0, few[2], few[1], 0];
        uint[] whole = [.. many, 0, many[4], 0];

        AssertMatchesPillow(5, bundled, new TestVp8lWriter(5, 1, bundled).Palette(few).Build(), "3 colours");
        AssertMatchesPillow(5, whole, new TestVp8lWriter(5, 4, whole).Palette(many).Build(), "17 colours");
    }

    [Fact]
    public void DataAfterTheLastPixelIsIgnored() =>
        AssertSame(Noise(Width * Height), Decode([.. Whole(), .. Enumerable.Repeat((byte)0xFF, 9)]));

    [Theory]
    [MemberData(nameof(DamageNames))]
    public void EachDamageHasItsMessage(string name)
    {
        var (data, problem) = Damages[name];

        var error = Assert.Throws<InvalidDataException>(() => Decode(data));

        Assert.Equal($"The WebP is damaged: {problem}.", error.Message);
    }

    // Nearly every symbol of these codes is over 8 bits long, and green's has a colour cache's 2,048 too, so 230 bytes of a file
    // take 9 KB of memory. A picture of 1,024 by 1,024 can have 65,536 such groups.
    [Fact]
    public void CodesThatTakeTooMuchMemoryAreRefused()
    {
        byte[] green = [1, .. Enumerable.Repeat((byte)12, 1_769), .. Enumerable.Repeat((byte)13, 558)];
        byte[] value = [1, 8, .. Enumerable.Repeat((byte)9, 254)];
        TestBitWriter PutGroup(TestBitWriter writer) =>
            writer.PutNormalCode(green).PutNormalCode(value).PutNormalCode(value).PutNormalCode(value).PutSimpleCode(0);

        // No transform, a cache of 11 bits, and blocks of 4 pixels that all have the last group.
        var data = new TestBitWriter()
            .Put(0b10, 2).Put(11, 4)
            .Put(1, 1).Put(0, 3)
            .Put(0, 1).PutSimpleCode(255).PutSimpleCode(255).PutSimpleCode(0).PutSimpleCode(255).PutSimpleCode(0);

        // Eight groups end on the same bit of a byte as they start on, so the bytes after that repeat.
        var (start, eight) = (data.Length / 8, PutGroup(new TestBitWriter()).Length);
        for (var i = 0; i < 9; i++)
        {
            PutGroup(data);
        }

        var bytes = data.ToArray();
        byte[] file =
        [
            .. TestWebP.Header(1_024, 1_024),
            .. bytes[..(start + 1)],
            .. Enumerable.Repeat(bytes[(start + 1)..(start + 1 + eight)], 65_536 / 8).SelectMany(repeated => repeated),
        ];

        var before = GC.GetAllocatedBytesForCurrentThread();
        var error = Assert.Throws<NotSupportedException>(() => new Vp8lDecoder(file.AsMemory(Vp8lHeader.Length), 1_024, 1_024));

        Assert.Equal("The WebP's prefix codes take more than the 268,435,456 bytes the library decodes.", error.Message);
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 200L << 20, 320L << 20);
    }

    private static uint[] Decode(byte[] data)
    {
        var header = Vp8lHeader.Read(data);
        var decoder = new Vp8lDecoder(data.AsMemory(Vp8lHeader.Length), header.Width, header.Height);
        var pixels = new uint[header.Width * header.Height];
        for (var y = 0; y < header.Height; y++)
        {
            decoder.ReadRow(pixels.AsSpan(y * header.Width, header.Width));
        }

        return pixels;
    }

    private static void AssertSame(uint[] expected, uint[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        var same = expected.AsSpan().CommonPrefixLength(actual);
        Assert.True(same == expected.Length, same < expected.Length ? $"Pixel {same} is {actual[same]:X8}, not {expected[same]:X8}." : "");
    }

    private static void AssertMatchesPillow(int width, uint[] pixels, byte[] data, string kind)
    {
        var path = GeneratedFiles.SaveAs(TestWebP.File(TestWebP.Chunk("VP8L", data)), $"-{kind.Replace(' ', '-').Replace(",", "")}.webp");
        AssertSame(pixels, Decode(data));

        var image = Pillow.ReadRgba(path);
        Assert.Equal((width, pixels.Length / width), (image.Width, image.Height));
        AssertSame(pixels, [.. image.Samples.Chunk(4).Select(rgba => ((uint)rgba[3] << 24) | ((uint)rgba[0] << 16) | ((uint)rgba[1] << 8) | rgba[2])]);
    }

    // Any pixels, or any of so many colours.
    private static uint[] Noise(int count, int colours = 0, bool opaque = false)
    {
        var random = new Random(251);
        var bytes = new byte[4 * (colours > 0 ? colours : count)];
        random.NextBytes(bytes);
        uint[] any = [.. MemoryMarshal.Cast<byte, uint>(bytes)];
        any = opaque ? [.. any.Select(pixel => pixel | 0xFF000000)] : any;
        return colours > 0 ? [.. Enumerable.Range(0, count).Select(_ => any[random.Next(colours)])] : any;
    }

    private static uint[] EveryColour(int colours)
    {
        var pixels = Noise(Width * Height);
        for (var i = colours; i < pixels.Length; i++)
        {
            pixels[i] = pixels[i * 7 % colours];
        }

        return pixels;
    }

    private static uint[] Repeated(int every, int count)
    {
        var noise = Noise(every);
        return [.. Enumerable.Range(0, count).Select(i => noise[i % every])];
    }

    // Each row as the first, of 5 colours in no order, so that a cache of 2 changes with nearly every pixel.
    private static uint[] SameRows() => [.. Enumerable.Repeat(Noise(Width, 5), Height).SelectMany(row => row)];

    // A colour for each block of 4 by 4 pixels, by the group that "groups of one colour" gives it.
    private static uint[] Striped()
    {
        var colours = Noise(4);
        return [.. Enumerable.Range(0, Width * Height).Select(i => colours[((i % Width / 4) + (2 * (i / Width / 4))) % 4])];
    }

    private static int EveryMode(int x, int y) => ((3 * x) + (5 * y)) % 14;

    // Of each sign, for each of the three parts.
    private static uint Element(int x, int y) =>
        (uint)(byte)((37 * x) + (11 * y) + 200) | ((uint)(byte)((91 * x) + (7 * y) + 3) << 8) | ((uint)(byte)((13 * x) + (201 * y)) << 16);

    private static TestVp8lWriter Everything(TestVp8lWriter writer) =>
        writer.Predict(2, EveryMode).Colour(2, Element).Green().Groups(2, (x, y) => (x + y) % 2);

    // A picture that has at most 256 colours when the palette's turn comes, though the transforms before it add some.
    private static (int Width, uint[] Pixels, Func<TestVp8lWriter, TestVp8lWriter> Write) InOrder(string order)
    {
        var late = order.IndexOf('i', StringComparison.Ordinal) > 0 && !order.StartsWith("gi", StringComparison.Ordinal);
        var colours = late ? 2 : order.Contains('i', StringComparison.Ordinal) ? 7 : 0;
        return (Width, Noise(Width * Height, colours), writer => order.Aggregate(writer, (written, kind) => kind switch
        {
            'p' => late ? written.Predict(2, (_, _) => 2) : written.Predict(2, EveryMode),
            'c' => written.Colour(late ? 9 : 2, Element),
            'g' => written.Green(),
            _ => written.Palette(),
        }));
    }

    private static byte[] Whole() => new TestVp8lWriter(Width, Height, Noise(Width * Height)).Build();

    private static byte[] WithPredictor(int mode) => new TestVp8lWriter(3, 2, Noise(6)).Predict(2, (_, _) => mode).Build();

    private static byte[] WithCache(uint bits) => Small(new TestBitWriter().Put(0b10, 2).Put(bits, 4).Put(0, 1));

    // The data of 3 by 2 pixels.
    private static byte[] Small(TestBitWriter data) => [.. TestWebP.Header(3, 2, alpha: true), .. data.ToArray()];

    // No transform, no colour cache and one group. The green code follows.
    private static TestBitWriter Start() => new TestBitWriter().Put(0, 3);

    // The codes after green's, each of one symbol, so they take no bits: red, blue, alpha, distance.
    private static TestBitWriter PutOthers(TestBitWriter writer) =>
        writer.PutSimpleCode(9).PutSimpleCode(7).PutSimpleCode(255).PutSimpleCode(0);

    // One pixel, and a copy.
    private static TestBitWriter Copying(int length, int distanceCode)
    {
        var (prefix, extra, count) = TestVp8lWriter.Prefixed(length);
        var (far, farExtra, farCount) = TestVp8lWriter.Prefixed(distanceCode);
        return Start()
            .PutCode(Lengths(280, (5, 1), (256 + prefix, 1)))
            .PutSimpleCode(9).PutSimpleCode(7).PutSimpleCode(255)
            .PutSimpleCode(far)
            .Put(0, 1)
            .Put(1, 1).Put(extra, count).Put(farExtra, farCount);
    }

    private static byte[] Lengths(int alphabet, params (int Symbol, byte Length)[] used)
    {
        var lengths = new byte[alphabet];
        foreach (var (symbol, length) in used)
        {
            lengths[symbol] = length;
        }

        return lengths;
    }

    // Symbols for so many lengths of 0.
    private static (int Symbol, uint Extra)[] Zeros(int count)
    {
        var symbols = new List<(int, uint)>();
        for (; count >= 11; count -= Math.Min(count, 138))
        {
            symbols.Add((18, (uint)Math.Min(count, 138) - 11));
        }

        return [.. symbols, .. Enumerable.Repeat((0, 0u), count)];
    }

    // The same code for each of the six pixels.
    private static (uint Bits, int Count)[] Repeat(uint bits, int count) => [.. Enumerable.Repeat((bits, count), 6)];
}
