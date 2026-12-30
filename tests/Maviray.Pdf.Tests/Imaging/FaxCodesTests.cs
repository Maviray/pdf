using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>The codes of ITU-T T.4 and T.6 (P4 image formats spec, TF-04), against a table of the tests' own.</summary>
public sealed class FaxCodesTests
{
    private const int RunBits = 13;
    private const int ModeBits = 7;

    private static readonly int[] Runs = [.. Enumerable.Range(0, 64), .. Enumerable.Range(1, 40).Select(step => 64 * step)];

    // By T.6's names.
    private static readonly (FaxMode Mode, string Code)[] Modes =
    [
        (FaxMode.Pass, "0001"), (FaxMode.Horizontal, "001"),
        (FaxMode.Left3, "0000010"), (FaxMode.Left2, "000010"), (FaxMode.Left1, "010"), (FaxMode.Vertical, "1"),
        (FaxMode.Right1, "011"), (FaxMode.Right2, "000011"), (FaxMode.Right3, "0000011"),
    ];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EachRunHasTheStandardsCode(bool black)
    {
        var found = 0;
        foreach (var run in Runs)
        {
            var code = TestFaxEncoder.Code(black, run);

            Assert.Equal(code, Text(FaxCodes.Run(black, run)));
            foreach (var bits in Starting(code, RunBits))
            {
                Assert.Equal((run, code.Length), (FaxCodes.FindRun(black, bits, out var length), length));
                found++;
            }
        }

        // Whatever else 13 bits can be starts with no code.
        Assert.Equal((1 << RunBits) - found, Enumerable.Range(0, 1 << RunBits).Count(bits => FaxCodes.FindRun(black, bits, out _) < 0));
    }

    [Fact]
    public void EachModeHasTheStandardsCode()
    {
        var found = 0;
        foreach (var (mode, code) in Modes)
        {
            Assert.Equal(code, Text(FaxCodes.Mode(mode)));
            foreach (var bits in Starting(code, ModeBits))
            {
                Assert.Equal((mode, code.Length), (FaxCodes.FindMode(bits, out var length), length));
                found++;
            }
        }

        Assert.Equal([-3, -2, -1, 0, 1, 2, 3], Modes[2..].Select(mode => (int)mode.Mode));
        var none = Enumerable.Range(0, 1 << ModeBits).Count(bits => FaxCodes.FindMode(bits, out _) == FaxMode.None);
        Assert.Equal((1 << ModeBits) - found, none);
    }

    private static string Text((int Bits, int Length) code) => Convert.ToString(code.Bits, 2).PadLeft(code.Length, '0');

    // Every number of so many bits that starts with the code.
    private static IEnumerable<int> Starting(string code, int length)
    {
        var free = length - code.Length;
        return Enumerable.Range(Convert.ToInt32(code, 2) << free, 1 << free);
    }
}
