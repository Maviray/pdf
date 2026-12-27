using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>The forward DCT in integers, against T.81's definition in doubles (spec JE-02, P4.7 plan, ruling 6).</summary>
public sealed class ForwardDctTests
{
    [Theory]
    [InlineData(127, 1_016)]
    [InlineData(-128, -1_024)]
    [InlineData(1, 8)]
    [InlineData(0, 0)]
    public void AFlatBlockHasOnlyADcCoefficient(int sample, int dc) =>
        Assert.Equal([(short)dc, .. new short[63]], Transform(Flat(sample), Quantizers(1)));

    // A DC of 8 or -8: half of 16, and less than half of 17.
    [Theory]
    [InlineData(1, 16, 1)]
    [InlineData(-1, 16, -1)]
    [InlineData(1, 17, 0)]
    [InlineData(-1, 17, 0)]
    public void AHalfIsRoundedAwayFromZero(int sample, int quantizer, int dc) =>
        Assert.Equal(dc, Transform(Flat(sample), Quantizers(quantizer))[0]);

    [Fact]
    public void ItIsNearTheExactTransform()
    {
        var random = new Random(233);
        var notNearest = 0;
        const int blocks = 2_000;
        for (var block = 0; block < blocks; block++)
        {
            var quantizer = new[] { 1, 2, 16, 99 }[block / 4 % 4];
            var samples = Samples(random, block % 4);
            var exact = ExactDct.Forward(samples);
            var actual = Transform(samples, Quantizers(quantizer));
            for (var k = 0; k < 64; k++)
            {
                var nearest = (int)Math.Round(exact[k] / quantizer, MidpointRounding.AwayFromZero);
                Assert.True(Math.Abs(nearest - actual[k]) <= 1, $"block {block}, coefficient {k}: {actual[k]}, and the exact is {exact[k] / quantizer}");
                notNearest += nearest == actual[k] ? 0 : 1;
            }
        }

        Assert.True(notNearest * 200 <= blocks * 64, $"{notNearest} of {blocks * 64} coefficients aren't the nearest integer");
    }

    // The samples are at one end where the coefficient's basis function is above 0, and at the other where it's below.
    [Fact]
    public void TheLargestCoefficientsFitBaseline()
    {
        for (var k = 0; k < 64; k++)
        {
            foreach (var sign in new[] { 1, -1 })
            {
                var samples = Enumerable.Range(0, 64).Select(i => (short)(sign * ExactDct.Basis(k, i) > 0 ? 127 : -128)).ToArray();

                var coefficients = Transform(samples, Quantizers(1));

                Assert.InRange(coefficients[0], -1_024, 1_016);
                Assert.All(coefficients[1..], coefficient => Assert.InRange(coefficient, -1_023, 1_023));
                Assert.True(k == 0 || sign * coefficients[k] > 800, $"coefficient {k} is {coefficients[k]}");
            }
        }
    }

    [Fact]
    public void EachCoefficientHasItsOwnQuantizer()
    {
        var samples = Samples(new Random(2), 0);
        var exact = ExactDct.Forward(samples);

        var actual = Transform(samples, [.. Enumerable.Range(1, 64).Select(quantizer => (ushort)quantizer)]);

        for (var k = 0; k < 64; k++)
        {
            Assert.InRange(actual[k] - (exact[k] / (k + 1)), -0.51, 0.51);
        }
    }

    private static short[] Flat(int sample) => [.. Enumerable.Repeat((short)sample, 64)];

    private static ushort[] Quantizers(int value) => [.. Enumerable.Repeat((ushort)value, 64)];

    private static short[] Transform(short[] samples, ushort[] quantizers)
    {
        var coefficients = new short[64];
        ForwardDct.Transform(samples, quantizers, coefficients);
        return coefficients;
    }

    // Noise, only the two ends, nearly flat, or a wave.
    private static short[] Samples(Random random, int kind)
    {
        var (level, phase) = (random.Next(-100, 101), random.NextDouble() * 6);
        return [.. Enumerable.Range(0, 64).Select(i => (short)(kind switch
        {
            0 => random.Next(-128, 128),
            1 => random.Next(2) == 0 ? -128 : 127,
            2 => level + random.Next(-3, 4),
            _ => (int)(120 * Math.Sin(phase + ((i % 8) * 0.5) + ((i / 8) * 0.3))),
        }))];
    }
}
