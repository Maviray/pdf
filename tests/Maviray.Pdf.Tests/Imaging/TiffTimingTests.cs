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
    private const int YCbCrSide = 9_456;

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
        ["Group 4, strips of 64 rows"] = () => Grey(46_336, 46_336, 1).Compression(4).Strips(64)
            .Segments(Same(Group4Encoder.Encode(Runs(46_336, 64, 100), 46_336, 64), 46_336 / 64)).Build(),
        ["YCbCr in JPEG tiles of 16 by 16"] = () => InTiles(16, 16, JpegEncoder.Encode(new byte[16 * 16 * 3], 16, 16, 3, (2, 2), 90)),
        ["YCbCr in one JPEG tile"] = () => InTiles(YCbCrSide, YCbCrSide + 16, Photo(YCbCrSide, YCbCrSide + 16)),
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
        var length = image.AsItIs(null).Length;
        var written = clock.Elapsed;

        output.WriteLine(
            $"{file.Length:N0} bytes, read in {read.TotalSeconds:0.0} s, written in {written.TotalSeconds:0.0} s to {length:N0}");
        Assert.InRange((long)image.Layout.Size, DecodedImage.DecodedLimit / 2, DecodedImage.DecodedLimit);
        Assert.True(read < TimeSpan.FromSeconds(10), $"Reading took {read.TotalSeconds:0.0} s.");
        Assert.True(written < TimeSpan.FromSeconds(30), $"Writing took {written.TotalSeconds:0.0} s.");
    }

    // Rows of single pixels: 16 million changes of colour, each a bit. To look for each one's place from the start of the row
    // above would take minutes.
    [Fact]
    public void ALongListOfChangesTakesTimeByItsLength()
    {
        const int Width = 65_535;
        const int Height = 256;
        SkipWithoutOptimization();
        var rows = new byte[(Width + 7) / 8 * Height];
        Array.Fill(rows, (byte)0b0101_0101);
        var file = Grey(Width, Height, 1).Compression(4).Segments(Group4Encoder.Encode(rows, Width, Height)).Build();
        Assert.InRange(file.Length, 2_000_000, 2_200_000);

        var clock = Stopwatch.StartNew();
        TiffImage.Read(file);

        output.WriteLine($"{file.Length:N0} bytes in {clock.Elapsed.TotalSeconds:0.00} s");
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(1), $"It took {clock.Elapsed.TotalSeconds:0.0} s.");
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

    // Rows of runs of 1 to the most pixels given, less one, black and white in turn.
    private static byte[] Runs(int width, int height, int most)
    {
        var random = new Random(254);
        var rows = new byte[(width + 7) / 8 * height];
        for (var y = 0; y < height; y++)
        {
            for (int x = random.Next(1, most), end; x < width; x = end + random.Next(1, most))
            {
                end = x + random.Next(1, most);
                for (; x < Math.Min(end, width); x++)
                {
                    rows[((width + 7) / 8 * y) + (x / 8)] |= (byte)(0x80 >> (x % 8));
                }
            }
        }

        return rows;
    }

    // As many copies of a tile as it takes, with their tables once in the page's field.
    private static byte[] InTiles(int width, int height, byte[] jpeg)
    {
        var count = (YCbCrSide + width - 1) / width * ((YCbCrSide + height - 1) / height);
        return TestTiffJpegs.Page(YCbCrSide, YCbCrSide, 6, 3).Tiles(width, height)
            .Segments(Same(TestTiffJpegs.WithoutTables(jpeg), count)).Bytes(TestTiffJpegs.JpegTables, TestTiffJpegs.Tables(jpeg)).Build();
    }

    // Slopes with some grain, at 4:2:0.
    private static byte[] Photo(int width, int height)
    {
        var random = new Random(254);
        var colour = new byte[3 * width * height];
        for (var i = 0; i < colour.Length; i++)
        {
            colour[i] = (byte)(((i / 64) & 0x7F) + random.Next(32));
        }

        return JpegEncoder.Encode(colour, width, height, 3, (2, 2), 90);
    }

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
