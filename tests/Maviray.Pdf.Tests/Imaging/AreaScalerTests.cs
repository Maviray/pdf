using System.Buffers.Binary;
using System.Numerics;
using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// The area average that images are scaled down by (P4 image downsampling spec, DS-03): exact until its one rounding, and
/// weighted by alpha where there is a mask.
/// </summary>
public sealed class AreaScalerTests
{
    private static readonly SampleFormat Grey = new(1, 1, 0);
    private static readonly SampleFormat GreyWithMask = new(1, 1, 1);

    // Of 3 pixels, the first new one covers the first whole and half of the second.
    [Fact]
    public void EachPixelIsWeightedByItsPart()
    {
        Assert.Equal([30, 200], Scaled([0, 90, 255], null, (3, 1), (2, 1), Grey).Colour);
        Assert.Equal([30, 200], Scaled([0, 90, 255], null, (1, 3), (1, 2), Grey).Colour);
    }

    [Fact]
    public void AHalfIsRoundedUp()
    {
        Assert.Equal([1], Scaled([0, 1], null, (2, 1), (1, 1), Grey).Colour);
        Assert.Equal([4], Scaled([2, 5], null, (1, 2), (1, 1), Grey).Colour);
        Assert.Equal([32_768], Scaled([65_535, 0], null, (2, 1), (1, 1), new SampleFormat(1, 2, 0)).Colour);
    }

    // A quarter. Rounded after each axis, it would become a half, and then 1.
    [Fact]
    public void ItIsRoundedOnce() => Assert.Equal([0], Scaled([0, 1, 0, 0], null, (2, 2), (1, 1), Grey).Colour);

    [Fact]
    public void TransparentPixelsDontDarkenTheEdge()
    {
        var (colour, mask) = Scaled([200, 0], [255, 0], (2, 1), (1, 1), GreyWithMask);

        Assert.Equal([200], colour);
        Assert.Equal([128], mask!);
    }

    // The second's alpha is a quarter, and becomes 0, so its one visible pixel doesn't give the colour alone.
    [Theory]
    [InlineData(new ushort[] { 10, 20 }, new ushort[] { 0, 0 }, 15)]
    [InlineData(new ushort[] { 80, 0, 0, 0 }, new ushort[] { 1, 0, 0, 0 }, 20)]
    public void AnInvisiblePixelTakesThePlainAverage(ushort[] colours, ushort[] alphas, int expected)
    {
        var (colour, mask) = Scaled(colours, alphas, (colours.Length, 1), (1, 1), GreyWithMask);

        Assert.Equal([expected], colour);
        Assert.Equal([0], mask!);
    }

    [Fact]
    public void ItIsTheExactAverage()
    {
        SampleFormat[] formats =
        [
            Grey, new(3, 1, 0), new(4, 1, 0), new(1, 2, 0), new(3, 2, 0),
            GreyWithMask, new(3, 1, 1), new(1, 2, 2), new(3, 2, 2), new(1, 2, 1), new(3, 2, 1),
        ];
        var random = new Random(234);
        for (var i = 0; i < 300; i++)
        {
            var format = formats[i % formats.Length];
            var from = (Width: random.Next(1, 41), Height: random.Next(1, 41));
            var to = (Width: random.Next(1, from.Width + 1), Height: random.Next(1, from.Height + 1));
            var colours = new ushort[from.Width * from.Height * format.Channels];
            for (var j = 0; j < colours.Length; j++)
            {
                colours[j] = (ushort)random.Next(1 << (8 * format.ColourBytes));
            }

            // A third of them 0, a third the most, and a third between, so that every kind of pixel appears.
            var most = (1 << (8 * format.MaskBytes)) - 1;
            var alphas = format.MaskBytes == 0 ? null : new ushort[from.Width * from.Height];
            for (var j = 0; j < alphas?.Length; j++)
            {
                alphas[j] = (ushort)(random.Next(3) switch { 0 => 0, 1 => most, _ => random.Next(most + 1) });
            }

            var (colour, mask) = Scaled(colours, alphas, from, to, format);

            var (expected, expectedMask) = ByDefinition(colours, alphas, from, to, format.Channels);
            Assert.Equal(expected, colour);
            Assert.Equal(expectedMask, mask);
        }
    }

    // As many samples as DS-06's limit lets through, each at its most: 65,535 squared, 2^25 times.
    [Fact]
    public void TheLargestSumsFit()
    {
        var (colour, mask) = AreaScaler.Scale(
            (_, colours, alphas) =>
            {
                colours.Fill(65_535);
                alphas.Fill(65_535);
            },
            (4_096, 8_192),
            (1, 1),
            new SampleFormat(3, 2, 2));

        Assert.Equal([255, 255, 255, 255, 255, 255], colour);
        Assert.Equal([255, 255], mask!);
    }

    [Fact]
    public void AnAxisCanStay()
    {
        ushort[] samples = [.. Enumerable.Range(0, 20).Select(value => (ushort)(10 * value))];

        Assert.Equal([25, 35, 45, 55, 65, 125, 135, 145, 155, 165], Scaled(samples, null, (5, 4), (5, 2), Grey).Colour);
        Assert.Equal([8, 32, 58, 82, 108, 132, 158, 182], Scaled(samples, null, (5, 4), (2, 4), Grey).Colour);
    }

    /// <summary>The image scaled, a sample in each element. Its rows must be asked for once each, from the top.</summary>
    internal static (int[] Colour, int[]? Mask) Scaled(
        ushort[] colours, ushort[]? alphas, (int Width, int Height) from, (int Width, int Height) to, SampleFormat format)
    {
        var next = 0;
        var (colour, mask) = AreaScaler.Scale(
            (row, rowColours, rowAlphas) =>
            {
                Assert.Equal(next++, row);
                colours.AsSpan(row * rowColours.Length, rowColours.Length).CopyTo(rowColours);
                Assert.Equal(alphas is null ? 0 : from.Width, rowAlphas.Length);
                alphas.AsSpan(row * rowAlphas.Length, rowAlphas.Length).CopyTo(rowAlphas);
            },
            from,
            to,
            format);
        Assert.Equal(from.Height, next);
        return (Samples(colour, format.ColourBytes), mask is null ? null : Samples(mask, format.MaskBytes));
    }

    /// <summary>The samples that <paramref name="data"/> holds, each of 1 byte or 2 big-endian.</summary>
    internal static int[] Samples(byte[] data, int bytes) => bytes == 1
        ? [.. data.Select(sample => (int)sample)]
        : [.. Enumerable.Range(0, data.Length / 2).Select(i => (int)BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(2 * i)))];

    // Each new pixel's average over the stored ones it covers, along both axes at once, in whole numbers of any size.
    private static (int[] Colour, int[]? Mask) ByDefinition(
        ushort[] colours, ushort[]? alphas, (int Width, int Height) from, (int Width, int Height) to, int channels)
    {
        var colour = new int[to.Width * to.Height * channels];
        var mask = alphas is null ? null : new int[to.Width * to.Height];
        var area = new BigInteger(from.Width) * from.Height;
        for (var pixel = 0; pixel < to.Width * to.Height; pixel++)
        {
            var across = Covered(pixel % to.Width, from.Width, to.Width).ToArray();
            var down = Covered(pixel / to.Width, from.Height, to.Height).ToArray();
            var parts = down.SelectMany(y => across.Select(x => (At: (y.Place * from.Width) + x.Place, Part: new BigInteger(x.Part) * y.Part))).ToArray();
            var alpha = alphas is null ? BigInteger.Zero : parts.Aggregate(BigInteger.Zero, (sum, part) => sum + (part.Part * alphas[part.At]));
            if (mask is not null)
            {
                mask[pixel] = Rounded(alpha, area);
            }

            for (var channel = 0; channel < channels; channel++)
            {
                colour[(pixel * channels) + channel] = mask is null || mask[pixel] == 0
                    ? Rounded(parts.Aggregate(BigInteger.Zero, (sum, part) => sum + (part.Part * colours[(part.At * channels) + channel])), area)
                    : Rounded(
                        parts.Aggregate(BigInteger.Zero, (sum, part) => sum + (part.Part * alphas![part.At] * colours[(part.At * channels) + channel])),
                        alpha);
            }
        }

        return (colour, mask);
    }

    // The stored places under a new one, and how much of each: a stored one is as long as there are new ones, and a new one
    // as there are stored ones.
    private static IEnumerable<(int Place, int Part)> Covered(int place, int stored, int scaled)
    {
        for (var at = 0; at < stored; at++)
        {
            var part = Math.Min((at + 1) * scaled, (place + 1) * stored) - Math.Max(at * scaled, place * stored);
            if (part > 0)
            {
                yield return (at, part);
            }
        }
    }

    private static int Rounded(BigInteger sum, BigInteger area) => (int)(((2 * sum) + area) / (2 * area));
}
