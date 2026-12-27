using System.Diagnostics;
using System.Reflection;
using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// The JPEGs that take the longest at the limit of DS-06 decode within IM-09's 10 seconds. They are small files: every
/// coefficient is 0. They are timed only when the library is optimized, and run alone, as <see cref="PngTimingTests"/> are.
/// </summary>
[Collection(nameof(TimingCollection))]
public sealed class JpegTimingTests(ITestOutputHelper output)
{
    // 1,158 blocks a side, at 200 bytes each. Every AC coefficient has a scan of its own, from Al 13, and thirteen
    // refinements, the most there may be: 882 scans, each of 41 end-of-band runs of 32,767 blocks. Without the mask of
    // each block's nonzero coefficients it takes 12 s or more.
    [Fact]
    public void RefinementsAtTheLimitDecodeInTenSeconds()
    {
        var run = JpegDamageTests.Packed(string.Concat(Enumerable.Repeat("0" + new string('1', 14), 41)));
        var file = Tables(0xE0).Frame(9_264, 9_264, 1, 0xC2).Segment(0xDA, [1, 1, 0, 0, 0, 0]).Raw(new byte[(1_158 * 1_158 / 8) + 1]);
        for (byte k = 1; k < 64; k++)
        {
            file.Segment(0xDA, [1, 1, 0, k, k, 13]).Raw(run);
            for (var low = 12; low >= 0; low--)
            {
                file.Segment(0xDA, [1, 1, 0, k, k, (byte)(((low + 1) << 4) | low)]).Raw(run);
            }
        }

        Timed(file.End().Build());
    }

    // 2,048 blocks a side, at 64 bytes each.
    [Fact]
    public void ASequentialImageAtTheLimitDecodesInTenSeconds() =>
        Timed(Tables(0x00).Frame(16_384, 16_384, 1).Segment(0xDA, [1, 1, 0, 0, 63, 0]).Raw(new byte[1 << 20]).End().Build());

    // Quantizers of 1, and in each Huffman table one code, 0: a DC difference of 0, and the AC symbol given.
    private static TestJpegBuilder Tables(byte ac) => new TestJpegBuilder()
        .Segment(0xDB, [0, .. Enumerable.Repeat((byte)1, 64)])
        .Segment(0xC4, [0x00, 1, .. new byte[15], 0, 0x10, 1, .. new byte[15], ac]);

    private void Timed(byte[] file)
    {
        var debuggable = typeof(JpegDecoder).Assembly.GetCustomAttribute<DebuggableAttribute>();
        Assert.SkipWhen(
            debuggable?.IsJITOptimizerDisabled == true,
            "Maviray.Pdf was built without optimization; run the tests with -c Release to time a JPEG.");

        var image = JpegImage.Read(file);
        var clock = Stopwatch.StartNew();
        var samples = JpegDecoder.Decode(image, out var problem);
        clock.Stop();
        output.WriteLine($"{file.Length:N0} bytes decoded in {clock.Elapsed.TotalSeconds:0.00} s");

        Assert.True(samples is not null, problem);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), $"It took {clock.Elapsed.TotalSeconds:0.0} s.");
    }
}
