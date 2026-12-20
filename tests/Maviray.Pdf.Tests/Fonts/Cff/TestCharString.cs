using System.Buffers.Binary;
using System.Globalization;

namespace Maviray.Pdf.Tests.Fonts.Cff;

/// <summary>
/// Writes Type 2 charstrings from text, so a test reads as the program it builds (P3.24 plan, Task 1). Tokens are
/// separated by spaces: an integer is written in its shortest integer form, a number with a point in 16.16 form, an
/// operator by its Type 2 name, <c>op15</c> or <c>esc6</c> for a reserved one, and <c>0xC0</c> as a raw byte.
/// </summary>
internal static class TestCharString
{
    private static readonly Dictionary<string, int> Operators = new(StringComparer.Ordinal)
    {
        ["hstem"] = 1, ["vstem"] = 3, ["vmoveto"] = 4, ["rlineto"] = 5, ["hlineto"] = 6, ["vlineto"] = 7,
        ["rrcurveto"] = 8, ["callsubr"] = 10, ["return"] = 11, ["endchar"] = 14, ["hstemhm"] = 18, ["hintmask"] = 19,
        ["cntrmask"] = 20, ["rmoveto"] = 21, ["hmoveto"] = 22, ["vstemhm"] = 23, ["rcurveline"] = 24,
        ["rlinecurve"] = 25, ["vvcurveto"] = 26, ["hhcurveto"] = 27, ["callgsubr"] = 29, ["vhcurveto"] = 30,
        ["hvcurveto"] = 31,
        ["dotsection"] = 0x0C00, ["and"] = 0x0C03, ["or"] = 0x0C04, ["not"] = 0x0C05, ["abs"] = 0x0C09,
        ["add"] = 0x0C0A, ["sub"] = 0x0C0B, ["div"] = 0x0C0C, ["neg"] = 0x0C0E, ["eq"] = 0x0C0F, ["drop"] = 0x0C12,
        ["put"] = 0x0C14, ["get"] = 0x0C15, ["ifelse"] = 0x0C16, ["random"] = 0x0C17, ["mul"] = 0x0C18,
        ["sqrt"] = 0x0C1A, ["dup"] = 0x0C1B, ["exch"] = 0x0C1C, ["index"] = 0x0C1D, ["roll"] = 0x0C1E,
        ["hflex"] = 0x0C22, ["flex"] = 0x0C23, ["hflex1"] = 0x0C24, ["flex1"] = 0x0C25,
    };

    /// <summary>The bytes of <paramref name="program"/>'s tokens.</summary>
    public static byte[] Of(string program)
    {
        var bytes = new List<byte>();
        foreach (var token in program.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (Operators.TryGetValue(token, out var code))
            {
                AddOperator(bytes, code);
            }
            else if (token.StartsWith("0x", StringComparison.Ordinal))
            {
                bytes.Add(byte.Parse(token.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
            }
            else if (token.StartsWith("op", StringComparison.Ordinal))
            {
                bytes.Add(byte.Parse(token.AsSpan(2), CultureInfo.InvariantCulture));
            }
            else if (token.StartsWith("esc", StringComparison.Ordinal))
            {
                bytes.Add(12);
                bytes.Add(byte.Parse(token.AsSpan(3), CultureInfo.InvariantCulture));
            }
            else if (token.Contains('.', StringComparison.Ordinal))
            {
                bytes.AddRange(Fixed(double.Parse(token, CultureInfo.InvariantCulture)));
            }
            else
            {
                bytes.AddRange(Integer(int.Parse(token, CultureInfo.InvariantCulture)));
            }
        }

        return [.. bytes];
    }

    /// <summary>The shortest Type 2 form of an integer from -32,768 to 32,767.</summary>
    public static byte[] Integer(int value) => value switch
    {
        >= -107 and <= 107 => [(byte)(value + 139)],
        >= 108 and <= 1131 => [(byte)(((value - 108) >> 8) + 247), (byte)((value - 108) & 0xFF)],
        >= -1131 and <= -108 => [(byte)(((-value - 108) >> 8) + 251), (byte)((-value - 108) & 0xFF)],
        >= short.MinValue and <= short.MaxValue => [28, (byte)(value >> 8), (byte)value],
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, "A Type 2 integer is from -32,768 to 32,767."),
    };

    /// <summary>The 16.16 form of a number, rounded to the nearest 1/65536.</summary>
    public static byte[] Fixed(double value)
    {
        var bytes = new byte[5];
        bytes[0] = 255;
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(1), (int)Math.Round(value * 65536, MidpointRounding.AwayFromZero));
        return bytes;
    }

    private static void AddOperator(List<byte> bytes, int code)
    {
        if (code >= 0x0C00)
        {
            bytes.Add(12);
        }

        bytes.Add((byte)(code & 0xFF));
    }
}
