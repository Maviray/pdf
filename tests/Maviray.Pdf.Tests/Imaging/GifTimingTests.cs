using System.Diagnostics;
using System.Reflection;
using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// A GIF as large as the limit allows is read at the call within IM-09's 10 seconds, though a file of 100 KB can hold one:
/// every pixel is decoded there, to check its colour. It is timed as <see cref="PngTimingTests"/> times a PNG.
/// </summary>
[Collection(nameof(TimingCollection))]
public sealed class GifTimingTests
{
    [Fact]
    public void AnImageAtTheLimitReadsInTenSeconds()
    {
        var debuggable = typeof(GifImage).Assembly.GetCustomAttribute<DebuggableAttribute>();
        Assert.SkipWhen(
            debuggable?.IsJITOptimizerDisabled == true,
            "Maviray.Pdf.Images was built without optimization; run the tests with -c Release to time a GIF.");
        const int Side = 16_384;
        Assert.Equal(DecodedImage.DecodedLimit, (long)Side * Side);
        var file = new TestGifBuilder(Side, Side, (255, 0, 0), (0, 0, 255)).ImageData(OneColour(Side * Side)).Build();

        var clock = Stopwatch.StartNew();
        var image = GifImage.Read(file);
        clock.Stop();

        Assert.Equal((Side, Side), (image.PixelWidth, image.PixelHeight));
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), $"It took {clock.Elapsed.TotalSeconds:0.0} s.");
    }

    // Pixels of index 0 in as few codes as LZW has: after a clear code and one pixel, each string is a pixel longer than the
    // one before, up to the code table's last, which repeats. Code 6, the first string, holds two pixels.
    private static byte[] OneColour(int pixels)
    {
        const int Clear = 4;
        const int End = 5;
        const int Before = 4;
        const int Last = 4_095;
        var codes = new List<int> { Clear, 0 };
        for (var (left, next) = (pixels - 1, Before + 2); left > 0;)
        {
            var length = Math.Min(left, next - Before);
            codes.Add(length == 1 ? 0 : Before + length);
            left -= length;
            next = Math.Min(next + 1, Last);
        }

        codes.Add(End);
        return TestGifBuilder.Codes(2, [.. codes]);
    }
}
