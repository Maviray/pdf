using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// TIFF pages of every colour, depth and alpha that the reader takes, in every compression and arrangement (P4.13 plan,
/// Task 4), with what is to be written for each: worked out from the samples the files are built from.
/// </summary>
internal static class TiffKinds
{
    /// <summary>What isn't an alpha, one that is multiplied into the colours, and one that isn't, in <c>ExtraSamples</c>.</summary>
    public const int Other = 0;
    public const int Associated = 1;
    public const int Unassociated = 2;

    /// <summary>The photometric interpretations and depths that spec TF-03 lists.</summary>
    public static IReadOnlyList<(int Photometric, int Bits)> Colours { get; } =
    [
        .. new[] { 1, 2, 4, 8, 16 }.SelectMany(bits => new[] { (0, bits), (1, bits) }),
        (2, 8), (2, 16),
        (3, 1), (3, 2), (3, 4), (3, 8),
        (5, 8), (5, 16),
    ];

    private static readonly (int Compression, bool Predictor)[] Compressions =
        [(1, false), (5, false), (5, true), (8, false), (8, true), (32_946, false), (32_773, false)];

    /// <summary>
    /// Every file of the given colours: its name, how to build it, and what is to be written. Where the alpha is multiplied in,
    /// the colours under an alpha of 0 are lost, and are given as 0 here (<see cref="ClearHidden"/>).
    /// </summary>
    public static IEnumerable<(string Name, Func<byte[]> File, SampleLayout Layout, byte[] Colour, byte[]? Mask, bool LosesColours)> All(
        int photometric, int bits)
    {
        var channels = photometric switch { 2 => 3, 5 => 4, _ => 1 };
        foreach (var (width, height) in new[] { (47, 61), (1, 1) })
        {
            foreach (var extra in new int?[] { null, Other, Associated, Unassociated }.Where(kind => photometric != 3 || kind != Associated))
            {
                var stored = channels + (extra is null ? 0 : 1);
                var (samples, map) = (Samples(width * height * stored, bits, stored), Samples(3 << bits, 16, 0));
                var (colour, mask) = Written(samples, (width, height), bits, photometric, channels, extra);
                var palette = photometric == 3
                    ? Enumerable.Range(0, 3 << bits).Select(i => (byte)(map[(i % 3 << bits) + (i / 3)] >> 8)).ToArray()
                    : [];
                var layout = new SampleLayout(width, height, channels, bits, mask is null ? 0 : Math.Max(8, bits), palette);
                if (extra == Associated && mask is not null)
                {
                    ClearHidden(layout, colour, mask);
                }

                foreach (var (arrangement, arrange) in Arrangements(stored))
                {
                    foreach (var (compression, predictor) in Compressions)
                    {
                        if (predictor && bits < 8)
                        {
                            continue;
                        }

                        foreach (var bigEndian in new[] { false, true })
                        {
                            byte[] Build()
                            {
                                var file = new TestTiffBuilder(bigEndian).Page(width, height, bits, photometric, samples)
                                    .Compression(compression, predictor);
                                _ = extra is { } kind ? file.Extra(kind) : file;
                                _ = photometric == 3 ? file.Field(320, 3, [.. map.Select(value => (long)value)]) : file;
                                return arrange(file).Build();
                            }

                            var name = $"{width} by {height}, photometric {photometric} at {bits} bits, extra {extra?.ToString() ?? "none"}, "
                                + $"{arrangement}, compression {compression}{(predictor ? " with the predictor" : "")}, {(bigEndian ? "MM" : "II")}";
                            yield return (name, Build, layout, colour, mask, extra == Associated);
                        }
                    }
                }
            }
        }
    }

    /// <summary>Makes the colours of the transparent pixels 0.</summary>
    public static void ClearHidden(SampleLayout layout, byte[] colour, byte[] mask)
    {
        var (pixelBits, alphaBytes) = (layout.Channels * layout.BitDepth, layout.MaskBits / 8);
        for (var i = 0; i < layout.Width * layout.Height; i++)
        {
            if (mask.AsSpan(i * alphaBytes, alphaBytes).IndexOfAnyExcept((byte)0) >= 0)
            {
                continue;
            }

            var first = (i / layout.Width * layout.RowBytes * 8) + (i % layout.Width * pixelBits);
            for (var bit = first; bit < first + pixelBits; bit++)
            {
                colour[bit / 8] &= (byte)~(0x80 >> (int)(bit % 8));
            }
        }
    }

    /// <summary>Each pixel's colour as one number, which tells it from another.</summary>
    public static ulong[] Pixels(SampleLayout layout, byte[] colour)
    {
        var pixelBits = layout.Channels * layout.BitDepth;
        var pixels = new ulong[layout.Width * layout.Height];
        for (var i = 0; i < pixels.Length; i++)
        {
            var first = (i / layout.Width * layout.RowBytes * 8) + (i % layout.Width * pixelBits);
            for (var bit = first; bit < first + pixelBits; bit++)
            {
                pixels[i] = (pixels[i] << 1) | ((uint)(colour[bit / 8] >> (int)(7 - (bit % 8))) & 1);
            }
        }

        return pixels;
    }

    // One strip, strips, tiles that start on a byte at any depth, and tiles that don't; together and in planes.
    private static IEnumerable<(string Name, Func<TestTiffBuilder, TestTiffBuilder> Arrange)> Arrangements(int channels)
    {
        (string, Func<TestTiffBuilder, TestTiffBuilder>)[] shapes =
        [
            ("one strip", file => file),
            ("strips of 7", file => file.Strips(7)),
            ("tiles of 16 by 32", file => file.Tiles(16, 32)),
            ("tiles of 10 by 6", file => file.Tiles(10, 6)),
        ];
        return channels == 1
            ? shapes
            : [.. shapes, .. shapes.Select(shape => ($"{shape.Item1}, in planes", InPlanes(shape.Item2)))];

        static Func<TestTiffBuilder, TestTiffBuilder> InPlanes(Func<TestTiffBuilder, TestTiffBuilder> arrange) => file => arrange(file).Planes();
    }

    // Any samples, with some runs of the same, and some at both ends: the predictor turns round there, and an alpha of 0 or
    // of all is a case of its own.
    private static int[] Samples(int count, int bits, int seed)
    {
        var random = new Random((bits * 10) + seed);
        var top = (1 << bits) - 1;
        var samples = new int[count];
        for (var i = 0; i < count; i++)
        {
            samples[i] = random.Next(8) switch
            {
                0 => 0,
                1 => top,
                2 or 3 when i > 0 => samples[i - 1],
                _ => random.Next(top + 1),
            };
        }

        return samples;
    }

    // The colours as PDF has them, and the alphas, where one isn't full.
    private static (byte[] Colour, byte[]? Mask) Written(
        int[] samples, (int Width, int Height) size, int bits, int photometric, int channels, int? extra)
    {
        var (top, stored) = ((1 << bits) - 1, channels + (extra is null ? 0 : 1));
        var (colour, mask, isOpaque) = (new List<byte>(), new List<byte>(), true);
        for (var y = 0; y < size.Height; y++)
        {
            var row = new TestTiffBitWriter();
            for (var x = 0; x < size.Width; x++)
            {
                var pixel = samples.AsSpan(((y * size.Width) + x) * stored, stored);
                var alpha = extra is Associated or Unassociated ? pixel[^1] : top;
                foreach (var sample in pixel[..channels])
                {
                    var value = extra == Associated ? alpha == 0 ? 0 : Math.Min(top, ((2L * sample * top) + alpha) / (2L * alpha)) : sample;
                    Put(row, photometric == 0 ? top - (int)value : (int)value, bits);
                }

                var alphas = new TestTiffBitWriter();
                Put(alphas, bits < 8 ? alpha * 255 / top : alpha, Math.Max(8, bits));
                mask.AddRange(alphas.ToArray());
                isOpaque &= alpha == top;
            }

            colour.AddRange(row.ToArray());
        }

        return ([.. colour], isOpaque ? null : [.. mask]);
    }

    // The high byte first.
    private static void Put(TestTiffBitWriter row, int value, int bits)
    {
        if (bits == 16)
        {
            row.Put(value >> 8, 8);
        }

        row.Put(value & 0xFF, Math.Min(8, bits));
    }
}
