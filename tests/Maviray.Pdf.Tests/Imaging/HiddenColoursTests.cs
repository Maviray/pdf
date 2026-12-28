using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>What the transparent pixels of a lossy WebP are given before it is scaled to a JPEG.</summary>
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
        HiddenColours.Spread(spread, alphas, width);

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

        HiddenColours.Spread(rgb, alphas, 300);

        Assert.Equal(Enumerable.Repeat(new byte[] { 10, 20, 30 }, 300 * 200).SelectMany(colour => colour), rgb);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(255)]
    public void OtherwiseNothingChanges(byte alpha)
    {
        byte[] rgb = [.. Enumerable.Range(0, 3 * 12 * 5).Select(i => (byte)i)];
        var spread = (byte[])rgb.Clone();

        HiddenColours.Spread(spread, [.. Enumerable.Repeat(alpha, 12 * 5)], 12);

        Assert.Equal(rgb, spread);
    }
}
