using System.Diagnostics;
using System.Reflection;
using Maviray.Pdf.Fluent.Nodes;
using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// A TIFF page as large as the limit allows is read at the call within IM-09's 10 seconds, though a small file can hold one:
/// every strip is decoded there, to find damage and transparency. And a scan of many pages is read in a time that grows with
/// its length, though each call walks the file (P4.13 plan, Task 6). It is timed as <see cref="PngTimingTests"/> times a PNG.
/// </summary>
[Collection(nameof(TimingCollection))]
public sealed class TiffTimingTests(ITestOutputHelper output)
{
    private const int Side = 16_384;

    // The most calls into each decoder for its bytes, and then the most work for a page's pixels.
    private static readonly Dictionary<string, Func<byte[]>> Pages = new()
    {
        ["LZW, one row a strip"] = () => Grey(Side, Side).Compression(5, predictor: true).Strips(1)
            .Segments(Same(TestTiffCodes.Lzw(new byte[Side]), Side)).Build(),
        ["Deflate, tiles of 16 by 16"] = () => Grey(Side, Side).Compression(8).Tiles(16, 16)
            .Segments(Same(TestTiffCodes.Deflate(new byte[256]), Side / 16 * (Side / 16))).Build(),
        ["PackBits"] = () => Grey(Side, Side).Compression(32773).Segments(Runs(Side * Side)).Build(),
        ["Deflate, one pixel wide"] = () => Grey(1, Side * Side).Compression(8).Segments(TestTiffCodes.Deflate(new byte[Side * Side])).Build(),
        ["1 bit, tiles that start inside a byte"] = () => Grey(36_000, 2 * Side, 1).Compression(8).Tiles(9, 2_048)
            .Segments(Same(TestTiffCodes.Deflate(new byte[2 * 2_048]), 36_000 / 9 * (2 * Side / 2_048))).Build(),
        ["a channel to drop at 1 bit"] = () => Grey(2 * Side, 2 * Side, 1).Field(277, 3, 2).Field(258, 3, 1, 1).Compression(8)
            .Segments(TestTiffCodes.Deflate(new byte[Side * Side])).Build(),
        ["a multiplied alpha, all but one pixel transparent"] = () => Grey(Side, Side / 2).Extra(TiffKinds.Associated).Field(277, 3, 2)
            .Field(258, 3, 8, 8).Compression(8).Segments(TestTiffCodes.Deflate([255, 255, .. new byte[(Side * Side) - 2]])).Build(),
    };

    public static TheoryData<string> PageNames => [.. Pages.Keys];

    [Theory]
    [MemberData(nameof(PageNames))]
    public void TheLargestPagesAreRead(string name)
    {
        SkipWithoutOptimization();
        var file = Pages[name]();

        var clock = Stopwatch.StartNew();
        var image = TiffImage.Read(file);
        var read = clock.Elapsed;
        clock.Restart();
        var (colour, _) = image.Decode();
        var decoded = clock.Elapsed;

        output.WriteLine($"{file.Length:N0} bytes, read in {read.TotalSeconds:0.0} s, decoded in {decoded.TotalSeconds:0.0} s to {colour.Length:N0}");
        Assert.InRange(colour.LongLength, DecodedImage.DecodedLimit / 2, DecodedImage.DecodedLimit);
        Assert.True(read < TimeSpan.FromSeconds(10), $"Reading took {read.TotalSeconds:0.0} s.");
        Assert.True(decoded < TimeSpan.FromSeconds(30), $"Decoding took {decoded.TotalSeconds:0.0} s.");
    }

    // Hashing the 25 MB for each page alone would take twice as long, or more.
    [Fact]
    public void ALongScanTakesTimeByItsLength()
    {
        const int Count = 500;
        const int Width = 1_000;
        const int Height = 400;
        SkipWithoutOptimization();
        var random = new Random(253);
        var builder = new TestTiffBuilder();
        for (var page = 0; page < Count; page++)
        {
            var data = new byte[Width / 8 * Height];
            random.NextBytes(data);
            builder.Page(Width, Height, 1, 0).Segments(data);
        }

        var file = builder.Build();
        Assert.InRange(file.Length, 25_000_000, 26_000_000);

        var clock = Stopwatch.StartNew();
        for (var page = 1; page <= Count; page++)
        {
            new ContainerSlot().Tiff(file, page);
        }

        output.WriteLine($"{Count} pages in {clock.Elapsed.TotalSeconds:0.00} s");
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(3), $"It took {clock.Elapsed.TotalSeconds:0.0} s.");
    }

    // 0.7 MB. Reading every directory of it for each page would take 10 seconds, and for a file of twice as many
    // pages four times that.
    [Fact]
    public void ManySmallPagesAreDrawnInTime()
    {
        const int Count = 6_000;
        SkipWithoutOptimization();
        var builder = new TestTiffBuilder();
        for (var page = 0; page < Count; page++)
        {
            builder.Page(1, 1, 8, 1, page % 256);
        }

        var file = builder.Build();

        var clock = Stopwatch.StartNew();
        for (var page = 1; page <= TiffFile.PageCount(file); page++)
        {
            new ContainerSlot().Tiff(file, page);
        }

        output.WriteLine($"{Count} pages in {file.Length:N0} bytes in {clock.Elapsed.TotalSeconds:0.00} s");
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5), $"It took {clock.Elapsed.TotalSeconds:0.0} s.");
    }

    // A file of 11 MB, in which each byte is the place of a tile of one pixel. More tiles are refused.
    [Fact]
    public void TheMostTilesTakeNoMoreThanALargePage()
    {
        const int Count = (int)(DecodedImage.DecodedLimit / 24);
        SkipWithoutOptimization();
        var file = new TestTiffBuilder().Page(Count, 1, 1, 1).Tiles(1, 1).Without(325)
            .Bytes(324, [.. Enumerable.Repeat((byte)8, Count)], 1).Build();
        var before = GC.GetAllocatedBytesForCurrentThread();

        var clock = Stopwatch.StartNew();
        var image = TiffImage.Read(file);
        var read = clock.Elapsed;

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        output.WriteLine($"{file.Length:N0} bytes, read in {read.TotalSeconds:0.0} s with {allocated:N0} bytes");
        Assert.Equal((Count, 1), (image.PixelWidth, image.PixelHeight));
        Assert.InRange(allocated, 0, DecodedImage.DecodedLimit + (2 * file.Length));
        Assert.True(read < TimeSpan.FromSeconds(10), $"Reading took {read.TotalSeconds:0.0} s.");
    }

    private static TestTiffBuilder Grey(int width, int height, int bits = 8) => new TestTiffBuilder().Page(width, height, bits, 1);

    private static byte[][] Same(byte[] segment, int count) => [.. Enumerable.Repeat(segment, count)];

    // Runs of 128 zeros.
    private static byte[] Runs(int length)
    {
        var data = new byte[length / 64];
        for (var i = 0; i < data.Length; i += 2)
        {
            data[i] = 0x81;
        }

        return data;
    }

    private static void SkipWithoutOptimization()
    {
        var debuggable = typeof(TiffImage).Assembly.GetCustomAttribute<DebuggableAttribute>();
        Assert.SkipWhen(
            debuggable?.IsJITOptimizerDisabled == true,
            "Maviray.Pdf.Images was built without optimization; run the tests with -c Release to time a TIFF.");
    }
}
