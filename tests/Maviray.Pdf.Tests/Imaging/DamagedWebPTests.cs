using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// WebP files are untrusted input (spec IM-09, RG-02): every truncation and every changed byte of nine small built files,
/// checked as <see cref="DamageCheck"/> says.
/// </summary>
public sealed class DamagedWebPTests
{
    internal static readonly string[] Kinds =
    [
        "plain", "predictor, colour, green, cache", "palette, groups, copies", "extended, alpha, Exif", "two frames",
        "lossy, segments, partitions", "lossy, subblocks, simple filter", RawAlpha, CompressedAlpha,
    ];

    private const string RawAlpha = "lossy, raw alpha";
    private const string CompressedAlpha = "lossy frame, compressed alpha";

    // Where the image data of a file without VP8X starts: after RIFF, its size, WEBP, VP8L and its size.
    private const int DataStart = 20;

    public static TheoryData<string> Files => new(Kinds);

    public static TheoryData<string> SimpleFiles => [.. Kinds[..3], .. Kinds[5..7]];

    [Theory]
    [MemberData(nameof(Files))]
    public void EveryTruncationReadsOrThrowsTheDocumentedExceptions(string kind) =>
        new DamageCheck($"WebP{Array.IndexOf(Kinds, kind)}").EveryTruncation(FileOf(kind));

    // RIFF's size gives away a file that is cut, so the decoder sees data that ends early only where the chunks are whole.
    [Theory]
    [MemberData(nameof(SimpleFiles))]
    public void EveryTruncationOfItsDataReadsOrThrowsTheDocumentedExceptions(string kind) =>
        new DamageCheck($"WebP{Array.IndexOf(Kinds, kind)}").EveryTruncation(
            FileOf(kind)[DataStart..], data => TestWebP.File(TestWebP.Chunk(kind.StartsWith("lossy", StringComparison.Ordinal) ? "VP8 " : "VP8L", data)));

    [Theory]
    [InlineData(RawAlpha)]
    [InlineData(CompressedAlpha)]
    public void EveryTruncationOfItsAlphaReadsOrThrowsTheDocumentedExceptions(string kind) =>
        new DamageCheck($"WebP{Array.IndexOf(Kinds, kind)}").EveryTruncation(AlphaOf(kind), alpha => WithAlpha(kind, alpha));

    [Theory]
    [MemberData(nameof(Files))]
    public void EveryByteChangeReadsOrThrowsTheDocumentedExceptions(string kind) =>
        new DamageCheck($"WebP{Array.IndexOf(Kinds, kind)}").EveryByteChange(FileOf(kind));

    internal static byte[] FileOf(string kind)
    {
        var random = new Random(251);
        uint[] Pixels(int count, int colours, bool opaque = true)
        {
            uint[] any = [.. Enumerable.Range(0, colours).Select(_ => (uint)random.NextInt64(1L << 32) | (opaque ? 0xFF000000 : 0))];
            return [.. Enumerable.Range(0, count).Select(_ => any[random.Next(colours)])];
        }

        return kind switch
        {
            "plain" => Simple(new TestVp8lWriter(9, 7, Pixels(63, 12))),
            "predictor, colour, green, cache" => Simple(new TestVp8lWriter(8, 6, Pixels(48, 3))
                .Predict(2, (x, y) => 5 + (3 * x) + (4 * y))
                .Colour(2, (x, y) => 0x00E01020u + (uint)(x + y))
                .Green()
                .Cache(3)),

            // Each row is as the first, so that a copy from the row above is right.
            "palette, groups, copies" => Simple(new TestVp8lWriter(12, 8, [.. Enumerable.Repeat(Pixels(12, 5), 8).SelectMany(row => row)])
                .Palette()
                .Groups(2, (x, y) => (x + y) % 2)
                .Copies(i => i >= 12 && i % 4 == 1 ? (3, 1) : null)),
            "extended, alpha, Exif" => TestWebP.File(
                TestWebP.Extended(7, 5, TestWebP.Alpha),
                Chunk(new TestVp8lWriter(7, 5, Pixels(35, 6, opaque: false))),
                TestWebP.Chunk("EXIF", TestJpegBuilder.ExifPayload(6, (300, 1), (300, 1), 2)[6..])),
            "lossy, segments, partitions" => Simple(Few(20, 35) with
            {
                PartitionCount = 4,
                Segments = new(false, [-8, 5, 40, -3], [-20, 9, 25, 43], [null, 90, 200]),
                ModeDeltas = [-12, 9, 9, 9],
            }),
            "lossy, subblocks, simple filter" => Simple(Few(34, 30) with { UsesSimpleFilter = true, Luma = _ => Vp8Mode.Subblocks }),
            RawAlpha or CompressedAlpha => WithAlpha(kind, AlphaOf(kind)),
            _ => TestWebP.File(
                TestWebP.Extended(9, 8, TestWebP.Animation),
                TestWebP.Chunk("ANIM", 10, 20, 30, 255, 0, 0),
                TestWebP.Frame(2, 2, 5, 4, Chunk(new TestVp8lWriter(5, 4, Pixels(20, 4)))),
                TestWebP.Frame(0, 0, 3, 2, Chunk(new TestVp8lWriter(3, 2, Pixels(6, 2))))),
        };
    }

    // An ALPH chunk's data: a gradient's, raw, and a horizontal filter's, compressed.
    private static byte[] AlphaOf(string kind)
    {
        byte[] alphas = [.. Enumerable.Range(0, 9 * 7).Select(i => (byte)((30 * (i % 9)) + (i / 9)))];
        return kind == RawAlpha ? TestWebPAlpha.Data(alphas, 9, 3) : TestWebPAlpha.Data(alphas, 9, 1, compressed: true);
    }

    // A picture of 9 by 7 pixels with that alpha, alone or as the first frame inside its canvas.
    private static byte[] WithAlpha(string kind, byte[] alpha)
    {
        byte[][] image = [TestWebP.Chunk("ALPH", alpha), TestWebP.Chunk("VP8 ", Few(9, 7).Build())];
        return kind == RawAlpha
            ? TestWebP.File([TestWebP.Extended(9, 7, TestWebP.Alpha), .. image])
            : TestWebP.File(
                TestWebP.Extended(13, 12, TestWebP.Animation),
                TestWebP.Chunk("ANIM", 10, 20, 30, 255, 0, 0),
                TestWebP.Frame(2, 4, 9, 7, image));
    }

    // Few coefficients, so that the file is small.
    private static TestVp8Writer Few(int width, int height)
    {
        var mixed = Vp8Kinds.Mixed(width, height);
        return mixed with { Coefficients = (index, block) => block % 5 == 4 ? FirstThree(mixed.Coefficients(index, block)) : [] };

        static int[] FirstThree(int[] values)
        {
            int[] first = [.. values.Take(3)];
            return first[..(Array.FindLastIndex(first, value => value != 0) + 1)];
        }
    }

    private static byte[] Simple(TestVp8lWriter writer) => TestWebP.File(Chunk(writer));

    private static byte[] Simple(TestVp8Writer writer) => TestWebP.File(TestWebP.Chunk("VP8 ", writer.Build()));

    private static byte[] Chunk(TestVp8lWriter writer) => TestWebP.Chunk("VP8L", writer.Build());
}
