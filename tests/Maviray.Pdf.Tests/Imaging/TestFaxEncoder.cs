using System.Text;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// Codes rows as a fax does, straight from the text of ITU-T T.4 and T.6 (P4.14 plan, Task 1): it looks at the pixels
/// themselves, where the library's own code goes by the places where the colour changes. A row's 1 is black.
/// </summary>
internal static class TestFaxEncoder
{
    /// <summary>T.4's end of a line.</summary>
    public const string LineEnd = "000000000001";

    private const int LongestRun = 2_560;

    // T.4's table 2, the codes of 0 to 63.
    private static readonly string[] WhiteCodes = Split(
        "00110101 000111 0111 1000 1011 1100 1110 1111 10011 10100 00111 01000 001000 000011 110100 110101 101010 101011 0100111 "
        + "0001100 0001000 0010111 0000011 0000100 0101000 0101011 0010011 0100100 0011000 00000010 00000011 00011010 00011011 "
        + "00010010 00010011 00010100 00010101 00010110 00010111 00101000 00101001 00101010 00101011 00101100 00101101 00000100 "
        + "00000101 00001010 00001011 01010010 01010011 01010100 01010101 00100100 00100101 01011000 01011001 01011010 01011011 "
        + "01001010 01001011 00110010 00110011 00110100");

    private static readonly string[] BlackCodes = Split(
        "0000110111 010 11 10 011 0011 0010 00011 000101 000100 0000100 0000101 0000111 00000100 00000111 000011000 0000010111 "
        + "0000011000 0000001000 00001100111 00001101000 00001101100 00000110111 00000101000 00000010111 00000011000 000011001010 "
        + "000011001011 000011001100 000011001101 000001101000 000001101001 000001101010 000001101011 000011010010 000011010011 "
        + "000011010100 000011010101 000011010110 000011010111 000001101100 000001101101 000011011010 000011011011 000001010100 "
        + "000001010101 000001010110 000001010111 000001100100 000001100101 000001010010 000001010011 000000100100 000000110111 "
        + "000000111000 000000100111 000000101000 000001011000 000001011001 000000101011 000000101100 000001011010 000001100110 "
        + "000001100111");

    // T.4's table 3a, the codes of 64 to 1,728 in steps of 64.
    private static readonly string[] WhiteMakeUps = Split(
        "11011 10010 010111 0110111 00110110 00110111 01100100 01100101 01101000 01100111 011001100 011001101 011010010 "
        + "011010011 011010100 011010101 011010110 011010111 011011000 011011001 011011010 011011011 010011000 010011001 010011010 "
        + "011000 010011011");

    private static readonly string[] BlackMakeUps = Split(
        "0000001111 000011001000 000011001001 000001011011 000000110011 000000110100 000000110101 0000001101100 0000001101101 "
        + "0000001001010 0000001001011 0000001001100 0000001001101 0000001110010 0000001110011 0000001110100 0000001110101 "
        + "0000001110110 0000001110111 0000001010010 0000001010011 0000001010100 0000001010101 0000001011010 0000001011011 "
        + "0000001100100 0000001100101");

    // T.4's table 3b, of 1,792 to 2,560, for both colours.
    private static readonly string[] MakeUps = Split(
        "00000001000 00000001100 00000001101 000000010010 000000010011 000000010100 000000010101 000000010110 000000010111 "
        + "000000011100 000000011101 000000011110 000000011111");

    /// <summary>The code of a run of at most 63, or of a multiple of 64 up to 2,560.</summary>
    public static string Code(bool black, int run) => run switch
    {
        < 64 => (black ? BlackCodes : WhiteCodes)[run],
        < 1_792 => (black ? BlackMakeUps : WhiteMakeUps)[(run / 64) - 1],
        _ => MakeUps[(run - 1_792) / 64],
    };

    /// <summary>The codes of a run of any length: make-up codes, and one of at most 63.</summary>
    public static string Run(bool black, int run)
    {
        var codes = new StringBuilder();
        for (; run > LongestRun; run -= LongestRun)
        {
            codes.Append(Code(black, LongestRun));
        }

        if (run >= 64)
        {
            codes.Append(Code(black, run / 64 * 64));
        }

        return codes.Append(Code(black, run % 64)).ToString();
    }

    /// <summary>The code of a mode of two dimensions: <c>P</c>, <c>H</c>, or a change from three to the left, -3, to three to the
    /// right.</summary>
    public static string Mode(int right) => right switch
    {
        0 => "1",
        1 => "011",
        2 => "000011",
        3 => "0000011",
        -1 => "010",
        -2 => "000010",
        _ => "0000010",
    };

    /// <summary>The data of a strip or tile.</summary>
    /// <param name="rows">Its rows, each a value of 0 or 1 a pixel.</param>
    /// <param name="fax">How they are coded.</param>
    public static byte[] Encode(IReadOnlyList<int[]> rows, TestFax fax)
    {
        var bits = new StringBuilder();
        for (var y = 0; y < rows.Count; y++)
        {
            var above = y == 0 ? new int[rows[y].Length] : rows[y - 1];
            var byTheRowAbove = fax.Compression == 4 || (fax.TwoDimensional && y % 4 != 0);
            if (fax.Compression == 2)
            {
                bits.Append('0', (8 - (bits.Length % 8)) % 8);
            }
            else if (fax is { Compression: 3, LineEnds: true })
            {
                AddLineEnd(bits, fax, byTheRowAbove);
            }

            bits.Append(byTheRowAbove ? Changes(rows[y], above) : Runs(rows[y]));
        }

        if (fax.Ends)
        {
            End(bits, fax);
        }

        return Bytes(bits.ToString(), fax.Turned);
    }

    /// <summary>The bytes that hold <paramref name="bits"/>, a text of 0 and 1, with zeros up to a whole byte.</summary>
    public static byte[] Bytes(string bits, bool turned = false)
    {
        var bytes = new byte[(bits.Length + 7) / 8];
        for (var i = 0; i < bits.Length; i++)
        {
            bytes[i / 8] |= (byte)((bits[i] - '0') << (turned ? i % 8 : 7 - (i % 8)));
        }

        return bytes;
    }

    // Six line ends of Group 3, which are its return to control, or two of Group 4, its end of a facsimile block.
    private static void End(StringBuilder bits, TestFax fax)
    {
        for (var i = 0; i < 6 && fax.Compression == 3; i++)
        {
            bits.Append(LineEnd).Append(fax.TwoDimensional ? "1" : "");
        }

        bits.Append(fax.Compression == 4 ? LineEnd + LineEnd : "");
    }

    private static void AddLineEnd(StringBuilder bits, TestFax fax, bool byTheRowAbove)
    {
        while (fax.Fill && (bits.Length + LineEnd.Length) % 8 != 0)
        {
            bits.Append('0');
        }

        bits.Append(LineEnd).Append(!fax.TwoDimensional ? "" : byTheRowAbove ? "0" : "1");
    }

    private static string Runs(int[] row)
    {
        var bits = new StringBuilder();
        for (var (x, colour) = (0, 0); x < row.Length; colour ^= 1)
        {
            var start = x;
            while (x < row.Length && row[x] == colour)
            {
                x++;
            }

            bits.Append(Run(colour == 1, x - start));
        }

        return bits.ToString();
    }

    // T.6, 2.2.
    private static string Changes(int[] row, int[] above)
    {
        var bits = new StringBuilder();
        for (var (at, colour) = (-1, 0); at < row.Length;)
        {
            var next = Next(row, at, 1 - colour);
            var after = Next(row, next, colour);
            var over = Next(above, at, 1 - colour);
            var overAfter = Next(above, over, colour);
            if (overAfter < next)
            {
                bits.Append("0001");
                at = overAfter;
            }
            else if (Math.Abs(next - over) <= 3)
            {
                bits.Append(Mode(next - over));
                (at, colour) = (next, 1 - colour);
            }
            else
            {
                bits.Append("001").Append(Run(colour == 1, next - Math.Max(at, 0))).Append(Run(colour == 0, after - next));
                at = after;
            }
        }

        return bits.ToString();
    }

    // The first pixel after one that has the colour given, while the one before it has the other. Before the row all is white.
    private static int Next(int[] row, int after, int colour)
    {
        for (var x = after + 1; x < row.Length; x++)
        {
            if (row[x] == colour && (x == 0 ? 0 : row[x - 1]) != colour)
            {
                return x;
            }
        }

        return row.Length;
    }

    private static string[] Split(string codes) => codes.Split(' ');
}
