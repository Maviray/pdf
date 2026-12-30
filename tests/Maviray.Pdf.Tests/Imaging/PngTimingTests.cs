using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// A PNG of one pixel a row, with as many rows as the limit allows, is read at the call within IM-09's 10 seconds. Its
/// rows come through a buffer and are unfiltered a block at a time, not by inflates and calls of their own (P2.12
/// review): at first it took 18 s, and on CI 11 s. They are timed only when the library is optimized, as CI builds it:
/// a debug build takes several times as long, and varies too much to time. They run alone (<see cref="TimingCollection"/>).
/// The largest PNG with a mask is also written, since its hidden colours are filled in then.
/// </summary>
[Collection(nameof(TimingCollection))]
public sealed class PngTimingTests(ITestOutputHelper output)
{
    [Fact]
    public void ANarrowGreyImageAtTheLimitReadsInTenSeconds() =>
        Timed(new TestPngBuilder(1, (int)PngImage.DecodedLimit, 0, 8).Build());

    // A palette's rows are unfiltered at the call, to read their indices.
    [Fact]
    public void ANarrowPaletteImageAtTheLimitReadsInTenSeconds() =>
        Timed(new TestPngBuilder(1, (int)PngImage.DecodedLimit, 3, 8).Palette((0, 0, 0)).Build());

    // The most pixels that the limit allows with a mask, all hidden but one, whose colour every other takes (IM-13).
    [Fact]
    public void TheLargestTransparentImageIsWritten()
    {
        const int Width = 16_000;
        const int Height = 14_900;
        SkipWithoutOptimization();
        var rows = new byte[Height * ((Width / 8) + 1)];
        rows[1] = 0x80;
        var data = new MemoryStream();
        using (var zlib = new ZLibStream(data, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(rows);
        }

        var image = PngImage.Read(new TestPngBuilder(Width, Height, 0, 1).ImageData(data.ToArray()).Transparency(0).Build());
        using var file = new PdfFileWriter(new MemoryStream(), new PdfWriterOptions { CompressionLevel = CompressionLevel.Optimal });

        var before = GC.GetAllocatedBytesForCurrentThread();
        var clock = Stopwatch.StartNew();
        image.Write(file, file.Reserve(), null);
        clock.Stop();
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        output.WriteLine($"{data.Length:N0} bytes, written in {clock.Elapsed.TotalSeconds:0.0} s, {allocated:N0} allocated");
        Assert.True(image.HasSoftMask);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(30), $"Writing took {clock.Elapsed.TotalSeconds:0.0} s.");
        Assert.True(allocated < 512L << 20, $"{allocated:N0} bytes were allocated.");
    }

    private static void SkipWithoutOptimization()
    {
        var debuggable = typeof(PngImage).Assembly.GetCustomAttribute<DebuggableAttribute>();
        Assert.SkipWhen(
            debuggable?.IsJITOptimizerDisabled == true,
            "Maviray.Pdf was built without optimization; run the tests with -c Release to time a large PNG.");
    }

    private static void Timed(byte[] file)
    {
        SkipWithoutOptimization();
        var clock = Stopwatch.StartNew();
        var image = PngImage.Read(file);
        clock.Stop();

        Assert.Equal(1, image.PixelWidth);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), $"It took {clock.Elapsed.TotalSeconds:0.0} s.");
    }
}
