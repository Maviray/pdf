using System.Diagnostics;
using System.Reflection;
using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// A PNG of one pixel a row, with as many rows as the limit allows, is read at the call within IM-09's 10 seconds. Its
/// rows come through a buffer and are unfiltered a block at a time, not by inflates and calls of their own (P2.12
/// review): at first it took 18 s, and on CI 11 s. They are timed only when the library is optimized, as CI builds it:
/// a debug build takes several times as long, and varies too much to time. They run alone (<see cref="TimingCollection"/>).
/// </summary>
[Collection(nameof(TimingCollection))]
public sealed class PngTimingTests
{
    [Fact]
    public void ANarrowGreyImageAtTheLimitReadsInTenSeconds() =>
        Timed(new TestPngBuilder(1, (int)PngImage.DecodedLimit, 0, 8).Build());

    // A palette's rows are unfiltered at the call, to read their indices.
    [Fact]
    public void ANarrowPaletteImageAtTheLimitReadsInTenSeconds() =>
        Timed(new TestPngBuilder(1, (int)PngImage.DecodedLimit, 3, 8).Palette((0, 0, 0)).Build());

    private static void Timed(byte[] file)
    {
        var debuggable = typeof(PngImage).Assembly.GetCustomAttribute<DebuggableAttribute>();
        Assert.SkipWhen(
            debuggable?.IsJITOptimizerDisabled == true,
            "Maviray.Pdf was built without optimization; run the tests with -c Release to time a narrow PNG.");

        var clock = Stopwatch.StartNew();
        var image = PngImage.Read(file);
        clock.Stop();

        Assert.Equal(1, image.PixelWidth);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), $"It took {clock.Elapsed.TotalSeconds:0.0} s.");
    }
}
