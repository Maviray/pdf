using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>The alpha of a lossy WebP (P4 image formats spec, WP-03), against the alphas it was built from and Pillow's.</summary>
public sealed class WebPAlphaTests
{
    private const int Width = 23;
    private const int Height = 17;

    // A ramp whose filters all have something to add, with places where the gradient leaves 0 to 255.
    private static readonly byte[] Alphas =
        [.. Enumerable.Range(0, Width * Height).Select(i => (byte)((11 * (i % Width)) + (9 * (i / Width)) + (Vp8Kinds.Noise(3, i) == 0 ? 90 : 0)))];

    public static TheoryData<int, bool> Kinds => new MatrixTheoryData<int, bool>([0, 1, 2, 3], [false, true]);

    [Theory]
    [MemberData(nameof(Kinds))]
    public void EachFilterMatchesTheWrittenAlphas(int filter, bool compressed)
    {
        var data = TestWebPAlpha.Data(Alphas, Width, filter, compressed);

        Assert.Equal(Alphas, Read(data));
        Assert.Equal(Alphas, Read([.. data, 1, 2, 3]));
        Assert.Equal(Alphas, Read(TestWebPAlpha.Data(Alphas, Width, filter, compressed, others: 0b1111)));

        var path = GeneratedFiles.SaveAs(File(data), $"-{filter}{(compressed ? "-compressed" : "")}.webp");
        Assert.Equal(Alphas, Pillow.ReadRgba(path).Samples.Where((_, i) => i % 4 == 3));
    }

    public static TheoryData<byte[], string> Damaged => new()
    {
        { [0b10, .. Alphas], "its alpha has compression 2, not 0 or 1" },
        { [0b11, .. Alphas], "its alpha has compression 3, not 0 or 1" },
        { TestWebPAlpha.Data(Alphas, Width)[..^1], "its image data ends before its last pixel" },
        { TestWebPAlpha.Data(Alphas, Width, compressed: true)[..^1], "its image data ends before its last pixel" },
        { [0], "its image data ends before its last pixel" },
    };

    [Theory]
    [MemberData(nameof(Damaged))]
    public void EachDamageHasItsMessage(byte[] data, string problem)
    {
        Assert.Equal($"The WebP is damaged: {problem}.", Assert.Throws<InvalidDataException>(() => Read(data)).Message);
        Assert.Equal($"The WebP is damaged: {problem}.", Assert.Throws<InvalidDataException>(() => WebPImage.Read(File(data))).Message);
    }

    private static byte[] Read(byte[] data)
    {
        var (alpha, read) = (new WebPAlpha(data, Width, Height), new byte[Width * Height]);
        for (var y = 0; y < Height; y++)
        {
            alpha.ReadRow(read.AsSpan(y * Width, Width));
        }

        return read;
    }

    private static byte[] File(byte[] alpha) => TestWebP.File(
        TestWebP.Extended(Width, Height, TestWebP.Alpha),
        TestWebP.Chunk("ALPH", alpha),
        TestWebP.Chunk("VP8 ", Vp8Kinds.Mixed(Width, Height).Build()));
}
