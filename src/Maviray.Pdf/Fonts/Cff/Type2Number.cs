using System.Buffers;
using System.Buffers.Binary;

namespace Maviray.Pdf.Fonts.Cff;

/// <summary>Writes numbers into Type 2 programs (P3.24 plan, ruling 13).</summary>
internal static class Type2Number
{
    private const long One = 65536;

    /// <summary>
    /// Writes a number given in 1/65536 units: a whole number from -32,768 to 32,767 in its shortest integer form, and any
    /// other in the 16.16 form, 255 and four bytes.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="units"/> doesn't fit the 16.16 form.</exception>
    public static void Write(IBufferWriter<byte> output, long units)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(units, int.MinValue);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(units, int.MaxValue);
        if (units % One != 0 || units / One is < short.MinValue or > short.MaxValue)
        {
            var fixedForm = output.GetSpan(5);
            fixedForm[0] = 255;
            BinaryPrimitives.WriteInt32BigEndian(fixedForm[1..], (int)units);
            output.Advance(5);
            return;
        }

        var value = (int)(units / One);
        var bytes = output.GetSpan(3);
        switch (value)
        {
            case >= -107 and <= 107:
                bytes[0] = (byte)(value + 139);
                output.Advance(1);
                break;
            case >= 108 and <= 1131:
                bytes[0] = (byte)(((value - 108) >> 8) + 247);
                bytes[1] = (byte)((value - 108) & 0xFF);
                output.Advance(2);
                break;
            case >= -1131 and <= -108:
                bytes[0] = (byte)(((-value - 108) >> 8) + 251);
                bytes[1] = (byte)((-value - 108) & 0xFF);
                output.Advance(2);
                break;
            default:
                bytes[0] = 28;
                BinaryPrimitives.WriteInt16BigEndian(bytes[1..], (short)value);
                output.Advance(3);
                break;
        }
    }
}
