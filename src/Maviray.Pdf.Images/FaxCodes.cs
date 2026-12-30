using System.Numerics;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// The codes of fax data (spec TF-04), as ITU-T T.4 and T.6 print them: those of the runs of a row, and those that go by the
/// row above.
/// </summary>
internal static class FaxCodes
{
    /// <summary>The bits of the longest code of a run.</summary>
    public const int RunBits = 13;

    /// <summary>The bits of the longest code of a mode.</summary>
    public const int ModeBits = 7;

    /// <summary>The longest run that has a code.</summary>
    public const int LongestRun = 2_560;

    /// <summary>A run from here on takes a code for its multiple of this, and then one for the rest.</summary>
    public const int Step = 64;

    // The first run that has the same code in both colours.
    private const int FirstShared = 1_792;

    // Each has a 1 before it, which tells its length. T.4, table 2: the runs of 0 to 63.
    private static readonly ushort[] White =
    [
        0b1_00110101, 0b1_000111, 0b1_0111, 0b1_1000, 0b1_1011, 0b1_1100, 0b1_1110, 0b1_1111, 0b1_10011, 0b1_10100,
        0b1_00111, 0b1_01000, 0b1_001000, 0b1_000011, 0b1_110100, 0b1_110101, 0b1_101010, 0b1_101011, 0b1_0100111,
        0b1_0001100, 0b1_0001000, 0b1_0010111, 0b1_0000011, 0b1_0000100, 0b1_0101000, 0b1_0101011, 0b1_0010011,
        0b1_0100100, 0b1_0011000, 0b1_00000010, 0b1_00000011, 0b1_00011010, 0b1_00011011, 0b1_00010010, 0b1_00010011,
        0b1_00010100, 0b1_00010101, 0b1_00010110, 0b1_00010111, 0b1_00101000, 0b1_00101001, 0b1_00101010, 0b1_00101011,
        0b1_00101100, 0b1_00101101, 0b1_00000100, 0b1_00000101, 0b1_00001010, 0b1_00001011, 0b1_01010010, 0b1_01010011,
        0b1_01010100, 0b1_01010101, 0b1_00100100, 0b1_00100101, 0b1_01011000, 0b1_01011001, 0b1_01011010, 0b1_01011011,
        0b1_01001010, 0b1_01001011, 0b1_00110010, 0b1_00110011, 0b1_00110100,
    ];

    private static readonly ushort[] Black =
    [
        0b1_0000110111, 0b1_010, 0b1_11, 0b1_10, 0b1_011, 0b1_0011, 0b1_0010, 0b1_00011, 0b1_000101, 0b1_000100,
        0b1_0000100, 0b1_0000101, 0b1_0000111, 0b1_00000100, 0b1_00000111, 0b1_000011000, 0b1_0000010111,
        0b1_0000011000, 0b1_0000001000, 0b1_00001100111, 0b1_00001101000, 0b1_00001101100, 0b1_00000110111,
        0b1_00000101000, 0b1_00000010111, 0b1_00000011000, 0b1_000011001010, 0b1_000011001011, 0b1_000011001100,
        0b1_000011001101, 0b1_000001101000, 0b1_000001101001, 0b1_000001101010, 0b1_000001101011, 0b1_000011010010,
        0b1_000011010011, 0b1_000011010100, 0b1_000011010101, 0b1_000011010110, 0b1_000011010111, 0b1_000001101100,
        0b1_000001101101, 0b1_000011011010, 0b1_000011011011, 0b1_000001010100, 0b1_000001010101, 0b1_000001010110,
        0b1_000001010111, 0b1_000001100100, 0b1_000001100101, 0b1_000001010010, 0b1_000001010011, 0b1_000000100100,
        0b1_000000110111, 0b1_000000111000, 0b1_000000100111, 0b1_000000101000, 0b1_000001011000, 0b1_000001011001,
        0b1_000000101011, 0b1_000000101100, 0b1_000001011010, 0b1_000001100110, 0b1_000001100111,
    ];

    // T.4, table 3a: 64 to 1,728, in steps of 64.
    private static readonly ushort[] WhiteSteps =
    [
        0b1_11011, 0b1_10010, 0b1_010111, 0b1_0110111, 0b1_00110110, 0b1_00110111, 0b1_01100100, 0b1_01100101,
        0b1_01101000, 0b1_01100111, 0b1_011001100, 0b1_011001101, 0b1_011010010, 0b1_011010011, 0b1_011010100,
        0b1_011010101, 0b1_011010110, 0b1_011010111, 0b1_011011000, 0b1_011011001, 0b1_011011010, 0b1_011011011,
        0b1_010011000, 0b1_010011001, 0b1_010011010, 0b1_011000, 0b1_010011011,
    ];

    private static readonly ushort[] BlackSteps =
    [
        0b1_0000001111, 0b1_000011001000, 0b1_000011001001, 0b1_000001011011, 0b1_000000110011, 0b1_000000110100,
        0b1_000000110101, 0b1_0000001101100, 0b1_0000001101101, 0b1_0000001001010, 0b1_0000001001011,
        0b1_0000001001100, 0b1_0000001001101, 0b1_0000001110010, 0b1_0000001110011, 0b1_0000001110100,
        0b1_0000001110101, 0b1_0000001110110, 0b1_0000001110111, 0b1_0000001010010, 0b1_0000001010011,
        0b1_0000001010100, 0b1_0000001010101, 0b1_0000001011010, 0b1_0000001011011, 0b1_0000001100100,
        0b1_0000001100101,
    ];

    // T.4, table 3b: 1,792 to 2,560, in steps of 64.
    private static readonly ushort[] SharedSteps =
    [
        0b1_00000001000, 0b1_00000001100, 0b1_00000001101, 0b1_000000010010, 0b1_000000010011, 0b1_000000010100,
        0b1_000000010101, 0b1_000000010110, 0b1_000000010111, 0b1_000000011100, 0b1_000000011101, 0b1_000000011110,
        0b1_000000011111,
    ];

    // T.6, table 1, in the order of FaxMode.
    private static readonly ushort[] Modes =
    [
        0b1_0000010, 0b1_000010, 0b1_010, 0b1_1, 0b1_011, 0b1_000011, 0b1_0000011, 0b1_0001, 0b1_001,
    ];

    // For all that the next bits can be, the run or mode whose code they start with, and the code's length, or 0.
    private static readonly (short Value, byte Length)[] WhiteRuns = Table(RunBits, Runs(black: false));
    private static readonly (short Value, byte Length)[] BlackRuns = Table(RunBits, Runs(black: true));
    private static readonly (short Value, byte Length)[] FoundModes =
        Table(ModeBits, Enumerable.Range((int)FaxMode.Left3, Modes.Length).Select(mode => (mode, Mode((FaxMode)mode))));

    /// <summary>The run whose code the next bits start with, or -1.</summary>
    /// <param name="black">Whether it is a run of black, and not of white.</param>
    /// <param name="bits">The next <see cref="RunBits"/> bits.</param>
    /// <param name="length">The bits of the code, or 0.</param>
    public static int FindRun(bool black, int bits, out int length)
    {
        (var run, length) = (black ? BlackRuns : WhiteRuns)[bits];
        return length == 0 ? -1 : run;
    }

    /// <summary>The mode whose code the next bits start with.</summary>
    /// <param name="bits">The next <see cref="ModeBits"/> bits.</param>
    /// <param name="length">The bits of the code, or 0.</param>
    public static FaxMode FindMode(int bits, out int length)
    {
        (var mode, length) = FoundModes[bits];
        return length == 0 ? FaxMode.None : (FaxMode)mode;
    }

    /// <summary>The code of a run.</summary>
    /// <param name="black">Whether it is a run of black, and not of white.</param>
    /// <param name="run">Its length: 0 to 63, or a multiple of <see cref="Step"/> up to <see cref="LongestRun"/>.</param>
    public static (int Bits, int Length) Run(bool black, int run) => Code(run switch
    {
        < Step => (black ? Black : White)[run],
        < FirstShared => (black ? BlackSteps : WhiteSteps)[(run / Step) - 1],
        _ => SharedSteps[(run - FirstShared) / Step],
    });

    /// <summary>The code of a mode.</summary>
    public static (int Bits, int Length) Mode(FaxMode mode) => Code(Modes[mode - FaxMode.Left3]);

    private static (int Bits, int Length) Code(ushort marked)
    {
        var length = BitOperations.Log2(marked);
        return (marked ^ (1 << length), length);
    }

    private static IEnumerable<(int Run, (int Bits, int Length) Code)> Runs(bool black)
    {
        for (var run = 0; run <= LongestRun; run += run < Step ? 1 : Step)
        {
            yield return (run, Run(black, run));
        }
    }

    private static (short Value, byte Length)[] Table(int bits, IEnumerable<(int Value, (int Bits, int Length) Code)> codes)
    {
        var table = new (short, byte)[1 << bits];
        foreach (var (value, code) in codes)
        {
            var free = bits - code.Length;
            Array.Fill(table, ((short)value, (byte)code.Length), code.Bits << free, 1 << free);
        }

        return table;
    }
}
