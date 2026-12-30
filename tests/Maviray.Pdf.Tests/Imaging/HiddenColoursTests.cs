using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// What the transparent pixels of an image are given: the colour of the nearest visible one.
/// </summary>
public sealed class HiddenColoursTests
{
    // A step to the side counts 3 and one across a corner 4, close to the real distances. Each pixel has a colour of its own.
    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(1, 40, 9)]
    [InlineData(40, 1, 9)]
    [InlineData(37, 23, 2)]
    [InlineData(37, 23, 50)]
    [InlineData(37, 23, 800)]
    public void EachTakesTheNearestVisibleColour(int width, int height, int oneIn)
    {
        var random = new Random(width + oneIn);
        byte[] rgb = [.. Enumerable.Range(0, width * height).SelectMany(i => new byte[] { (byte)i, (byte)(i >> 8), 77 })];
        byte[] alphas = [.. Enumerable.Range(0, width * height).Select(_ => (byte)(random.Next(oneIn) == 0 ? random.Next(1, 256) : 0))];
        alphas[(width * height) - 1] = 1;
        var visible = Enumerable.Range(0, alphas.Length).Where(i => alphas[i] != 0).ToList();

        var spread = (byte[])rgb.Clone();
        Spread(spread, alphas, width);

        for (var i = 0; i < alphas.Length; i++)
        {
            var from = spread[3 * i] | (spread[(3 * i) + 1] << 8);
            Assert.Equal(77, spread[(3 * i) + 2]);
            Assert.Contains(from, visible);
            Assert.Equal(visible.Min(other => Distance(i, other)), Distance(i, from));
        }

        int Distance(int one, int other)
        {
            var (across, down) = (Math.Abs((one % width) - (other % width)), Math.Abs((one / width) - (other / width)));
            return (3 * Math.Max(across, down)) + Math.Min(across, down);
        }
    }

    // Further than the distances are counted.
    [Theory]
    [InlineData(0)]
    [InlineData(299)]
    [InlineData(300 * 150)]
    [InlineData((300 * 200) - 1)]
    public void OneVisiblePixelFillsAll(int at)
    {
        var rgb = new byte[3 * 300 * 200];
        var alphas = new byte[300 * 200];
        alphas[at] = 1;
        (rgb[3 * at], rgb[(3 * at) + 1], rgb[(3 * at) + 2]) = (10, 20, 30);

        Spread(rgb, alphas, 300);

        Assert.Equal(Enumerable.Repeat(new byte[] { 10, 20, 30 }, 300 * 200).SelectMany(colour => colour), rgb);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(255)]
    public void OtherwiseNothingChanges(byte alpha)
    {
        byte[] rgb = [.. Enumerable.Range(0, 3 * 12 * 5).Select(i => (byte)i)];
        var spread = (byte[])rgb.Clone();

        Spread(spread, [.. Enumerable.Repeat(alpha, 12 * 5)], 12);

        Assert.Equal(rgb, spread);
    }

    // At 16 bits, an alpha is over 0 by either of its bytes.
    [Fact]
    public void AnAlphaCanHaveTwoBytes()
    {
        int[] pixels = [0, 1, 2, 3, 4, 5];

        HiddenColours.Spread([0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0], 2, 6, (from, to) => pixels[to] = pixels[from]);

        Assert.Equal([1, 1, 1, 4, 4, 4], pixels);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void APixelsBytesStayTogether(int size)
    {
        byte[] Pixels(params int[] from) =>
            [.. from.SelectMany(pixel => Enumerable.Range(size * pixel, size).Select(value => (byte)value))];
        var colours = Pixels(0, 1, 2, 3, 4, 5);

        HiddenColours.Spread([0, 9, 0, 0, 0, 255], 3, colours);

        Assert.Equal(Pixels(1, 1, 1, 1, 1, 5), colours);
    }

    // A logo of one colour, its edge half transparent, on transparent black: libwebp puts black there, and most programs do.
    // A lossy WebP's is in LossyWebPImageTests.HiddenPixelsTakeTheNearestColour.
    [Theory]
    [InlineData("gif")]
    [InlineData("webp")]
    [InlineData("bmp")]
    [InlineData("tiff")]
    [InlineData("png")]
    public void NoFormatLeavesAFringe(string format)
    {
        const int Side = 16;
        const uint Solid = 0xFFC81E3C;
        const uint Edge = 0x80C81E3C;
        uint[] pixels = [.. Enumerable.Range(0, Side * Side).Select(i => (i % Side) switch { < 7 => Solid, 7 => Edge, _ => 0u })];

        var written = DecodedPixels.Rgba(Read()).Chunk(4).ToList();

        // A GIF's pixel is there or not.
        Assert.All(written, pixel => Assert.Equal([200, 30, 60], pixel[..3]));
        Assert.Equal(pixels.Select(pixel => format == "gif" && pixel != 0 ? 255 : pixel >> 24), written.Select(pixel => (uint)pixel[3]));

        DecodedImage Read() => format switch
        {
            "gif" => GifImage.Read(new TestGifBuilder(Side, Side, [(0, 0, 0), (200, 30, 60)]).Transparent(0)
                .Pixels([.. pixels.Select(pixel => (byte)(pixel == 0 ? 0 : 1))]).Build()),
            "webp" => WebPImage.Read(TestWebP.File(TestWebP.Chunk("VP8L", new TestVp8lWriter(Side, Side, pixels).Build()))),
            "bmp" => BmpImage.Read(new TestBmpBuilder(Side, Side, 32).Header(56).Masks(0xFF0000, 0xFF00, 0xFF, 0xFF000000)
                .Values(pixels).Build()),
            "png" => PngImage.Read(new TestPngBuilder(Side, Side, 6, 8)
                .Pixels([.. pixels.SelectMany(pixel => new[] { 16, 8, 0, 24 }.Select(bit => (ushort)(byte)(pixel >> bit)))]).Build()),
            _ => TiffImage.Read(new TestTiffBuilder()
                .Page(Side, Side, 8, 2, [.. pixels.SelectMany(pixel => new[] { 16, 8, 0, 24 }.Select(bit => (int)(byte)(pixel >> bit)))])
                .Extra(TiffKinds.Unassociated).Build()),
        };
    }

    private static void Spread(byte[] rgb, byte[] alphas, int width) => HiddenColours.Spread(alphas, width, rgb);
}
