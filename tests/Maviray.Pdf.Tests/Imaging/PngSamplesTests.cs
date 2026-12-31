using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// A PNG's samples as they are scaled (P4 image downsampling spec, DS-05): 8 or 16 bits, a palette's colours in place of
/// its indices, and the transparency at its own depth.
/// </summary>
public sealed class PngSamplesTests
{
    private static readonly (byte R, byte G, byte B)[] Palette = [(255, 0, 0), (10, 200, 30), (40, 50, 160), (0, 0, 0), (250, 251, 252)];

    /// <summary>Colour type, bit depth, interlaced, and <c>tRNS</c> where the type allows it.</summary>
    public static TheoryData<int, int, bool, bool> Kinds()
    {
        var data = new TheoryData<int, int, bool, bool>();
        foreach (var (type, depths) in new[] { (0, new[] { 1, 2, 4, 8, 16 }), (2, [8, 16]), (3, [1, 2, 4, 8]), (4, [8, 16]), (6, [8, 16]) })
        {
            foreach (var depth in depths)
            {
                data.Add(type, depth, false, false);
                data.Add(type, depth, true, false);
                if (type < 4)
                {
                    data.Add(type, depth, false, true);
                }
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void EachKindExpands(int type, int depth, bool interlaced, bool transparency)
    {
        var builder = Builder(type, depth, interlaced, transparency);
        var image = PngImage.Read(builder.Build());
        var (colours, alphas, format) = Expanded(builder, depth, transparency);

        var samples = image.Samples();

        Assert.Equal(format, image.Layout.Expanded);
        for (var row = 0; row < builder.Height; row++)
        {
            var colour = new ushort[builder.Width * format.Channels];
            var alpha = new ushort[format.MaskBytes == 0 ? 0 : builder.Width];

            samples.CopyRow(row, colour, alpha);

            Assert.Equal(colours.AsSpan(row * colour.Length, colour.Length).ToArray(), colour);
            Assert.Equal(alphas.AsSpan(row * alpha.Length, alpha.Length).ToArray(), alpha);
        }
    }

    /// <summary>
    /// A PNG of seeded samples. With <paramref name="transparency"/>, a grey or RGB one's key is its first pixel, and a
    /// palette's first entries have an alpha of their own, but not its last.
    /// </summary>
    internal static TestPngBuilder Builder(int type, int depth, bool interlaced, bool transparency, int width = 19, int height = 13)
    {
        var builder = new TestPngBuilder(width, height, type, depth, interlaced);
        var values = type == 3 ? Math.Min(1 << depth, Palette.Length) : 1 << depth;
        var random = new Random(234);
        ushort[] samples = [.. Enumerable.Range(0, width * height * builder.Channels).Select(_ => (ushort)random.Next(values))];
        builder.Pixels(samples);
        if (type == 3)
        {
            builder.Palette(Palette[..values]);
        }

        return transparency ? builder.Transparency(type == 3 ? Alphas(depth) : samples[..builder.Channels]) : builder;
    }

    /// <summary>What a <see cref="Builder"/>'s image holds once expanded, worked out from its samples.</summary>
    internal static (ushort[] Colours, ushort[]? Alphas, SampleFormat Format) Expanded(TestPngBuilder builder, int depth, bool transparency)
    {
        var (type, channels, samples) = (builder.ColourType, builder.Channels, builder.Samples!);
        var hasAlpha = type is 4 or 6;
        var pixels = samples.Chunk(channels).ToArray();
        ushort[]? alphas = (hasAlpha, transparency, type) switch
        {
            (true, _, _) => [.. pixels.Select(pixel => pixel[^1])],
            (_, false, _) => null,
            (_, _, 3) => [.. samples.Select(index => index < Alphas(depth).Length ? Alphas(depth)[index] : (ushort)255)],
            _ => [.. pixels.Select(pixel => pixel.SequenceEqual(pixels[0]) ? (ushort)0 : (ushort)255)],
        };
        var written = alphas is null
            ? pixels
            : DecodedPixels.WithHiddenColours(pixels, alphas, builder.Width, hasAlpha ? channels - 1 : channels);
        ushort[] colours = type switch
        {
            3 => [.. written.SelectMany(pixel => new ushort[] { Palette[pixel[0]].R, Palette[pixel[0]].G, Palette[pixel[0]].B })],
            0 when depth < 8 => [.. written.Select(pixel => (ushort)(pixel[0] * 255 / ((1 << depth) - 1)))],
            _ => [.. written.SelectMany(pixel => hasAlpha ? pixel[..^1] : pixel)],
        };
        var bytes = depth == 16 ? 2 : 1;
        return (colours, alphas, new SampleFormat(type is 0 or 4 ? 1 : 3, bytes, alphas is null ? 0 : hasAlpha ? bytes : 1));
    }

    private static ushort[] Alphas(int depth) => depth == 1 ? [100] : [0, 128];
}
