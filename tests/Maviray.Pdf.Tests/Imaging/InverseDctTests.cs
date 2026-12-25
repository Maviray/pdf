using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>The inverse DCT in integers, against T.81's definition in doubles (spec JD-03, P4.6 plan, ruling 10).</summary>
public sealed class InverseDctTests
{
    // T.81, Figure 5: the row and column of each zigzag position, written out as a path so the test doesn't share a table
    // with the library.
    private static readonly int[] Natural = [.. ZigzagPath()];

    [Theory]
    [InlineData(0, 128)]
    [InlineData(8, 129)]
    [InlineData(4, 129)]
    [InlineData(-4, 128)]
    [InlineData(-5, 127)]
    [InlineData(1016, 255)]
    [InlineData(-1024, 0)]
    [InlineData(32767, 255)]
    [InlineData(-32768, 0)]
    public void ADcCoefficientFillsTheBlock(int dc, byte sample)
    {
        var coefficients = new short[64];
        coefficients[0] = (short)dc;

        Assert.All(Transform(coefficients, 1), actual => Assert.Equal(sample, actual));
    }

    [Fact]
    public void ItIsNearTheExactTransform()
    {
        var random = new Random(232);
        var (samples, notNearest) = (0, 0);
        for (var block = 0; block < 2_000; block++)
        {
            var most = new[] { 5, 40, 300, 1_000 }[block % 4];
            var coefficients = new short[64];
            for (var count = new[] { 2, 8, 64 }[block % 3]; count > 0; count--)
            {
                coefficients[random.Next(64)] = (short)random.Next(-most, most + 1);
            }

            var exact = Exact(coefficients, 1);
            var actual = Transform(coefficients, 1);
            for (var i = 0; i < 64; i++)
            {
                var nearest = Nearest(exact[i]);
                Assert.True(Math.Abs(nearest - actual[i]) <= 1, $"block {block}, sample {i}: {actual[i]}, and the exact is {exact[i]}");
                notNearest += nearest == actual[i] ? 0 : 1;
                samples++;
            }
        }

        Assert.True(notNearest * 200 <= samples, $"{notNearest} of {samples} samples aren't the nearest integer");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ItDoesNotOverflow(int pattern)
    {
        var coefficients = new short[64];
        for (var k = 0; k < 64; k++)
        {
            var positive = pattern switch { 0 => true, 1 => false, 2 => k % 2 == 0, _ => (k / 3) % 2 == 0 };
            coefficients[k] = (short)(positive ? 2_047 : -2_048);
        }

        Assert.Equal(Exact(coefficients, 65_535).Select(Nearest), Transform(coefficients, 65_535).Select(sample => (int)sample));
    }

    [Fact]
    public void EachCoefficientHasItsOwnQuantizer()
    {
        var coefficients = Enumerable.Range(0, 64).Select(k => (short)((k % 5) - 2)).ToArray();
        var quantizers = Enumerable.Range(0, 64).Select(k => (ushort)(k + 1)).ToArray();
        var samples = new byte[64];

        InverseDct.Transform(coefficients, quantizers, samples, 8);

        var whole = coefficients.Zip(quantizers, (coefficient, quantizer) => (short)(coefficient * quantizer)).ToArray();
        Assert.Equal(Transform(whole, 1), samples);
    }

    [Fact]
    public void SamplesOutsideTheBlockAreUntouched()
    {
        var samples = Enumerable.Repeat((byte)7, 160).ToArray();

        InverseDct.Transform(new short[64], Quantizers(1), samples, 20);

        for (var i = 0; i < samples.Length; i++)
        {
            Assert.Equal(i % 20 < 8 ? 128 : 7, samples[i]);
        }
    }

    private static ushort[] Quantizers(ushort value) => [.. Enumerable.Repeat(value, 64)];

    private static byte[] Transform(short[] coefficients, ushort quantizer)
    {
        var samples = new byte[64];
        InverseDct.Transform(coefficients, Quantizers(quantizer), samples, 8);
        return samples;
    }

    private static int Nearest(double value) => (int)Math.Clamp(Math.Floor(value + 0.5), 0, 255);

    // T.81, A.3.3, and the level shift of A.3.1.
    private static double[] Exact(short[] coefficients, int quantizer)
    {
        var exact = new double[64];
        for (var i = 0; i < 64; i++)
        {
            var (y, x) = Math.DivRem(i, 8);
            var sum = 0.0;
            for (var k = 0; k < 64; k++)
            {
                var (v, u) = Math.DivRem(Natural[k], 8);
                var scale = (u == 0 ? Math.Sqrt(0.5) : 1) * (v == 0 ? Math.Sqrt(0.5) : 1) / 4;
                sum += scale * coefficients[k] * quantizer * Math.Cos((((2 * x) + 1) * u * Math.PI) / 16) * Math.Cos((((2 * y) + 1) * v * Math.PI) / 16);
            }

            exact[i] = sum + 128;
        }

        return exact;
    }

    private static IEnumerable<int> ZigzagPath()
    {
        for (var diagonal = 0; diagonal < 15; diagonal++)
        {
            for (var step = 0; step <= diagonal; step++)
            {
                var (row, column) = diagonal % 2 == 0 ? (diagonal - step, step) : (step, diagonal - step);
                if (row < 8 && column < 8)
                {
                    yield return (row * 8) + column;
                }
            }
        }
    }
}
