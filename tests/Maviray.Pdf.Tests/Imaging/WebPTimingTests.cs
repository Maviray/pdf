using System.Diagnostics;
using System.Reflection;
using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// A WebP as large as the limit allows is read at the call within IM-09's 10 seconds, though a file of 50 bytes can hold one:
/// every pixel is decoded there, to find damage and transparency. It is timed as <see cref="PngTimingTests"/> times a PNG. A
/// lossy one is also written, since its JPEG takes the memory that the other formats' samples would (P4.12 plan, Task 6).
/// </summary>
[Collection(nameof(TimingCollection))]
public sealed class WebPTimingTests(ITestOutputHelper output)
{
    // 89,473,024 pixels, the most that 256 MiB holds at 3 bytes.
    private const int Width = 16_384;
    private const int Height = 5_461;

    public static TheoryData<string> Files => ["cache codes", "every transform"];

    [Theory]
    [MemberData(nameof(Files))]
    public void AnImageAtTheLimitReadsInTenSeconds(string kind)
    {
        SkipWithoutOptimization();
        var writer = new TestBitWriter();
        _ = kind == "cache codes" ? PutCacheCodes(writer) : PutEveryTransform(writer);
        var file = TestWebP.File(TestWebP.Chunk("VP8L", [.. TestWebP.Header(Width, Height), .. writer.ToArray()]));

        var clock = Stopwatch.StartNew();
        var image = WebPImage.Read(file);
        clock.Stop();

        Assert.Equal((Width, Height), (image.PixelWidth, image.PixelHeight));
        Assert.True(file.Length < 100, $"The file has {file.Length} bytes.");
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), $"It took {clock.Elapsed.TotalSeconds:0.0} s.");
    }

    // The largest that a lossy image's 16,383 pixels across allow, of mixed modes and coefficients.
    [Fact]
    public void TheLargestLossyImageIsWritten()
    {
        const int LossyWidth = 16_383;
        SkipWithoutOptimization();
        var file = TestWebP.File(TestWebP.Chunk("VP8 ", ManyMacroblocks(LossyWidth, Height)));

        var clock = Stopwatch.StartNew();
        var image = WebPImage.Read(file);
        var read = clock.Elapsed;
        var before = GC.GetAllocatedBytesForCurrentThread();
        clock.Restart();
        var streams = image.AsItIs(null);
        var written = clock.Elapsed;
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        output.WriteLine(
            $"{file.Length:N0} bytes, read in {read.TotalSeconds:0.0} s, written in {written.TotalSeconds:0.0} s as {streams.Length:N0}, {allocated:N0} allocated");
        Assert.Equal((LossyWidth, Height), (image.PixelWidth, image.PixelHeight));
        Assert.Equal("DCTDecode", streams.Colours.EncodedWith?.Value);
        Assert.True(read < TimeSpan.FromSeconds(10), $"Reading took {read.TotalSeconds:0.0} s.");
        Assert.True(written < TimeSpan.FromSeconds(30), $"Writing took {written.TotalSeconds:0.0} s.");
        Assert.True(allocated < 400L << 20, $"{allocated:N0} bytes were allocated.");
    }

    // The codes are the one part that a file can make large beside its pixels (P4.11 plan, ruling 9).
    [Fact]
    public void ManyGroupsOfCodesStayUnderTheLimit()
    {
        var file = TestWebP.File(TestWebP.Chunk("VP8L", ManyGroups()));

        var before = GC.GetAllocatedBytesForCurrentThread();
        var image = WebPImage.Read(file);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal((1_024, 1_024), (image.PixelWidth, image.PixelHeight));
        Assert.True(allocated < DecodedImage.DecodedLimit, $"{allocated:N0} bytes were allocated.");
    }

    private static void SkipWithoutOptimization()
    {
        var debuggable = typeof(WebPImage).Assembly.GetCustomAttribute<DebuggableAttribute>();
        Assert.SkipWhen(
            debuggable?.IsJITOptimizerDisabled == true,
            "Maviray.Pdf.Images was built without optimization; run the tests with -c Release to time a WebP.");
    }

    // The coefficients of a few macroblocks over and over, as making each one up takes long. One macroblock in 16 has
    // subblocks, since the modes of more don't fit the first partition.
    private static byte[] ManyMacroblocks(int width, int height)
    {
        const int Count = 97;
        var mixed = Vp8Kinds.Mixed(width, height, most: 12);
        var coefficients = Enumerable.Range(0, Count).Select(index => Enumerable.Range(0, 25).Select(block => mixed.Coefficients(index, block)).ToArray()).ToArray();
        return (mixed with
        {
            Luma = index => index % 16 == 0 ? Vp8Mode.Subblocks : (Vp8Mode)Vp8Kinds.Noise(4, index),
            Coefficients = (index, block) => coefficients[index % Count][block],
        }).Build();
    }

    // Every pixel is the colour cache's, which holds nothing but 0, on the opaque black that predictor 0 gives.
    private static TestBitWriter PutCacheCodes(TestBitWriter writer)
    {
        const int CacheCode = 256 + 24;
        PutTransform(writer, 0, 0).Put(0, 1).Put(1, 1).Put(1, 4).Put(0, 1);
        var green = new byte[CacheCode + 2];
        green[CacheCode] = 1;
        return PutOthers(writer.PutNormalCode(green));
    }

    // Predictor 13 throughout, the slowest, and a palette of 256, which leaves a pixel an index.
    private static TestBitWriter PutEveryTransform(TestBitWriter writer)
    {
        writer.Put(1, 1).Put(2, 2);
        PutTransform(writer, 1, 0x7F7F7F);
        PutTransform(writer, 0, 13 << 8);
        PutOneValue(writer.Put(1, 1).Put(3, 2).Put(255, 8), 0x00010101);
        return PutOneValue(writer.Put(0, 1).Put(0, 1), 90 << 8);
    }

    // A predictor or colour transform whose blocks, the smallest, all have one value.
    private static TestBitWriter PutTransform(TestBitWriter writer, uint kind, uint value) =>
        PutOneValue(writer.Put(1, 1).Put(kind, 2).Put(0, 3), value);

    // An image of one value, without a colour cache. Each code has one symbol, so its pixels take no bits.
    private static TestBitWriter PutOneValue(TestBitWriter writer, uint value) =>
        PutOthers(writer.Put(0, 1).PutSimpleCode((byte)(value >> 8)), value);

    // The codes after green's: red, blue, alpha, distance.
    private static TestBitWriter PutOthers(TestBitWriter writer, uint value = 0) =>
        writer.PutSimpleCode((byte)(value >> 16)).PutSimpleCode((byte)value).PutSimpleCode((byte)(value >> 24)).PutSimpleCode(0);

    // 1,024 by 1,024 pixels, whose blocks of 4 by 4 each have a group of codes, all with 16 symbols of 1 to 15 bits.
    private static byte[] ManyGroups()
    {
        const int Groups = 256 * 256;
        var writer = new TestBitWriter().Put(0, 2).Put(1, 1).Put(0, 3);

        // The image of the groups' numbers, in green and red.
        int[] all = [.. Enumerable.Range(0, 256)];
        var (green, red) = (TestBitWriter.Flat(all, 280), TestBitWriter.Flat(all, 256));
        writer.Put(0, 1).PutCode(green).PutCode(red).PutSimpleCode(0).PutSimpleCode(0).PutSimpleCode(0);
        var (greenCodes, redCodes) = (TestBitWriter.Codes(green), TestBitWriter.Codes(red));
        for (var group = 0; group < Groups; group++)
        {
            writer.Put(greenCodes[group & 255], redCodes[group >> 8]);
        }

        (int, uint)[] lengths = [.. Enumerable.Range(1, 15).Select(length => (length, 0u)), (15, 0u)];
        for (var code = 0; code < 5 * Groups; code++)
        {
            writer.PutNormalCode(lengths, limit: (4, 16));
        }

        // Each pixel is four times symbol 0, whose code is one bit of 0.
        for (var pixels = 0; pixels < 1_024 * 1_024; pixels += 8)
        {
            writer.Put(0, 32);
        }

        return [.. TestWebP.Header(1_024, 1_024), .. writer.ToArray()];
    }
}
