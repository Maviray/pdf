namespace Maviray.Pdf.Fonts.Cff;

/// <summary>
/// Writes a CFF DICT (spec CF-03; P3.25 plan, ruling 5): integers in their shortest form, offsets always in form 29 so a
/// DICT's length is known before the offsets it holds, operands copied as a font writes them, and operators, an escaped
/// one as 12 and its second byte.
/// </summary>
internal sealed class CffDictWriter
{
    private readonly List<byte> _bytes = [];

    /// <summary>The number of bytes written.</summary>
    public int Length => _bytes.Count;

    /// <summary>Writes <paramref name="value"/> in the shortest of the forms 32 to 254, 28 and 29.</summary>
    public CffDictWriter Integer(int value)
    {
        switch (value)
        {
            case >= -107 and <= 107:
                _bytes.Add((byte)(value + 139));
                break;
            case >= 108 and <= 1131:
                _bytes.Add((byte)(((value - 108) >> 8) + 247));
                _bytes.Add((byte)(value - 108));
                break;
            case >= -1131 and <= -108:
                _bytes.Add((byte)(((-value - 108) >> 8) + 251));
                _bytes.Add((byte)(-value - 108));
                break;
            case >= short.MinValue and <= short.MaxValue:
                _bytes.Add(28);
                _bytes.Add((byte)(value >> 8));
                _bytes.Add((byte)value);
                break;
            default:
                return Offset(value);
        }

        return this;
    }

    /// <summary>Writes <paramref name="value"/> in form 29, five bytes, whatever its size.</summary>
    public CffDictWriter Offset(int value)
    {
        _bytes.Add(29);
        _bytes.Add((byte)(value >> 24));
        _bytes.Add((byte)(value >> 16));
        _bytes.Add((byte)(value >> 8));
        _bytes.Add((byte)value);
        return this;
    }

    /// <summary>Copies operands' bytes as they are.</summary>
    public CffDictWriter Operands(ReadOnlySpan<byte> bytes)
    {
        _bytes.AddRange(bytes);
        return this;
    }

    /// <summary>Writes an operator; an escaped one, from <c>0x0C00</c>, as 12 and its low byte.</summary>
    public CffDictWriter Operator(int op)
    {
        if (op >= 0x0C00)
        {
            _bytes.Add(12);
        }

        _bytes.Add((byte)op);
        return this;
    }

    /// <summary>The DICT's bytes.</summary>
    public byte[] ToArray() => [.. _bytes];
}
