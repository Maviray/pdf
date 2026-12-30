using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// The fully transparent pixels of a PNG take the colour of the visible one nearest to them, in every kind of PNG that has them
/// (P5 accessible PDF spec, IM-13).
/// </summary>
public sealed class PngHiddenColoursTests
{
    private const int Width = 19;
    private const int Height = 13;

    /// <summary>Colour type, bit depth and interlaced, of every kind that can have transparency.</summary>
    public static TheoryData<int, int, bool> Kinds()
    {
        var data = new TheoryData<int, int, bool>();
        foreach (var (type, depths) in new[] { (0, new[] { 1, 2, 4, 8, 16 }), (2, [8, 16]), (3, [1, 2, 4, 8]), (4, [8, 16]), (6, [8, 16]) })
        {
            foreach (var depth in depths)
            {
                data.Add(type, depth, false);
                data.Add(type, depth, true);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void EachHiddenPixelTakesTheNearestColour(int type, int depth, bool interlaced)
    {
        var image = Image(type, depth, interlaced, number => number % 3);
        var (stored, storedMask, _) = PngDecoder.Decode(image);

        var (written, mask) = image.Decode();

        Assert.Equal(storedMask, mask);
        var (before, alphas) = Pixels(image, stored, mask);
        var (after, _) = Pixels(image, written, mask);
        var visible = Enumerable.Range(0, alphas.Length).Where(pixel => alphas[pixel] > 0).ToList();
        Assert.InRange(visible.Count, 20, alphas.Length - 20);
        for (var pixel = 0; pixel < alphas.Length; pixel++)
        {
            var nearest = visible.Min(other => Distance(pixel, other));
            Assert.Contains(after[pixel], visible.Where(other => Distance(pixel, other) == nearest).Select(other => before[other]));
        }

        // The bits after a row's last pixel stay 0.
        var rowBytes = (int)image.Layout.RowBytes;
        var padding = (8 * rowBytes) - (Width * image.Layout.Channels * depth);
        Assert.All(written.Chunk(rowBytes), row => Assert.Equal(0, row[^1] & ((1 << padding) - 1)));
    }

    // Without a pixel to fill in, or without a colour to give it.
    [Theory]
    [MemberData(nameof(Kinds))]
    public void OtherwiseTheSamplesAreTheFiles(int type, int depth, bool interlaced)
    {
        foreach (var alpha in new[] { 0, 1, 2 })
        {
            var image = Image(type, depth, interlaced, _ => alpha);
            var (stored, storedMask, _) = PngDecoder.Decode(image);

            var (written, mask) = image.Decode();

            Assert.NotNull(mask);
            Assert.Equal(alpha == 0, mask.All(value => value == 0));
            Assert.Equal(storedMask, mask);
            Assert.Equal(stored, written);
        }
    }

    // Most PNGs with an alpha channel hide nothing. Such a one takes its samples and its mask, and no byte a pixel more.
    [Theory]
    [InlineData(8)]
    [InlineData(16)]
    public void WithoutAHiddenPixelNoMemoryIsTaken(int depth)
    {
        const int Side = 1_000;
        var opaque = Enumerable.Repeat((ushort)(depth == 8 ? 0xFF : 0xFFFF), 4 * Side * Side);
        var image = PngImage.Read(new TestPngBuilder(Side, Side, 6, depth).Pixels([.. opaque]).Build());
        image.Decode();

        var before = GC.GetAllocatedBytesForCurrentThread();
        image.Decode();
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.InRange(allocated, (long)image.Layout.Size, (long)image.Layout.Size + 500_000);
    }

    // A PNG whose pixels are hidden where the alpha chosen for them, from a random number, is 0. Where the kind has an alpha
    // channel, 1 is the least alpha there is, and 2 the greatest. A palette's second colour is a third as opaque as the others.
    private static PngImage Image(int type, int depth, bool interlaced, Func<int, int> alpha)
    {
        var random = new Random((100 * type) + depth);
        var builder = new TestPngBuilder(Width, Height, type, depth, interlaced);
        var top = (1 << depth) - 1;
        var step = (type, depth) switch { (3, _) => 1, (_, 16) => 0x1234, (_, 8) => 0x35, _ => 1 };
        var most = Math.Min(top, 3);
        int[] alphas = [.. Enumerable.Range(0, Width * Height).Select(pixel => alpha(random.Next(300)))];
        builder.Pixels([.. alphas.SelectMany(value => Pixel(value).Select(sample => (ushort)sample))]);
        if (type == 3)
        {
            builder.Palette([.. Enumerable.Range(0, most + 1).Select(entry => ((byte)(60 * entry), (byte)(200 - entry), (byte)entry))]);
        }

        ushort[] transparency = type switch { 0 => [0], 2 => [0, 0, 0], 3 => [0, 90], _ => [] };
        return PngImage.Read((transparency.Length > 0 ? builder.Transparency(transparency) : builder).Build());

        // The key, or the palette's transparent entry, is 0.
        int[] Pixel(int value) => type switch
        {
            0 or 3 => [value == 0 ? 0 : step * random.Next(1, most + 1)],
            2 => value == 0 ? [0, 0, 0] : [step * random.Next(1, most + 1), step * random.Next(most + 1), step * random.Next(most + 1)],
            4 => [step * random.Next(most + 1), value == 2 ? top : value],
            _ => [step * random.Next(most + 1), step * random.Next(most + 1), step * random.Next(most + 1), value == 2 ? top : value],
        };
    }

    // Each pixel's colours, as text to compare, and the alphas.
    private static (string[] Colours, ushort[] Alphas) Pixels(PngImage image, byte[] colour, byte[]? mask)
    {
        var samples = new DecodedSamples(image.Layout, colour, mask);
        var channels = image.Layout.Expanded.Channels;
        var (colours, alphas) = (new List<string>(), new List<ushort>());
        for (var y = 0; y < Height; y++)
        {
            var (row, rowAlphas) = (new ushort[Width * channels], new ushort[Width]);
            samples.CopyRow(y, row, rowAlphas);
            colours.AddRange(row.Chunk(channels).Select(pixel => string.Join(' ', pixel)));
            alphas.AddRange(rowAlphas);
        }

        return ([.. colours], [.. alphas]);
    }

    // As HiddenColours counts it: 3 for a step to the side, and 4 for one across a corner.
    private static int Distance(int one, int other)
    {
        var (across, down) = (Math.Abs((one % Width) - (other % Width)), Math.Abs((one / Width) - (other / Width)));
        return (3 * Math.Max(across, down)) + Math.Min(across, down);
    }
}
