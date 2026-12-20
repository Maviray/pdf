using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace Maviray.Pdf.Fonts.Cff;

/// <summary>
/// A CFF DICT: operands, then their operator, until the DICT's end (spec CF-01; P3.24 plan, ruling 5). Integers come in
/// the forms 28, 29 and 32 to 254, and reals in form 30, whose nibbles are parsed with the invariant culture. Every
/// entry is kept in order, and a repeated operator's last entry is the one that counts, as fontTools reads it.
/// </summary>
internal sealed class CffDict
{
    private const int MaxOperands = 48;

    private CffDict(IReadOnlyList<CffDictEntry> entries) => Entries = entries;

    /// <summary>The entries, in the DICT's order.</summary>
    public IReadOnlyList<CffDictEntry> Entries { get; }

    /// <summary>Reads the DICT of <paramref name="length"/> bytes at <paramref name="offset"/>, spending its length.</summary>
    /// <param name="table">The <c>CFF </c> table.</param>
    /// <param name="offset">Where the DICT starts.</param>
    /// <param name="length">The DICT's length.</param>
    /// <param name="name">The DICT's name in messages, such as "Top DICT" or "Font DICT 1's Private DICT".</param>
    /// <exception cref="InvalidDataException">The DICT is damaged.</exception>
    public static CffDict Read(FontTableReader table, int offset, int length, string name)
    {
        table.Spend(length);
        var data = table.Slice(offset, length);
        var entries = new List<CffDictEntry>();
        var values = new List<double>();
        var start = 0;
        var i = 0;
        while (i < data.Length)
        {
            var b0 = data[i];
            if (b0 <= 21)
            {
                var op = (int)b0;
                var next = i + 1;
                if (b0 == 12)
                {
                    if (next >= data.Length)
                    {
                        throw table.Error($"has an operator that runs past the end of its {name}");
                    }

                    op = 0x0C00 | data[next];
                    next++;
                }

                entries.Add(new CffDictEntry(op, data[start..i].ToArray(), [.. values]));
                values.Clear();
                i = start = next;
                continue;
            }

            if (values.Count == MaxOperands)
            {
                throw table.Error($"has more than {MaxOperands} operands before an operator in its {name}");
            }

            double value;
            switch (b0)
            {
                case 28:
                    value = BinaryPrimitives.ReadInt16BigEndian(Need(table, data, i + 1, 2, name));
                    i += 3;
                    break;
                case 29:
                    value = BinaryPrimitives.ReadInt32BigEndian(Need(table, data, i + 1, 4, name));
                    i += 5;
                    break;
                case 30:
                    (value, i) = ReadReal(table, data, i + 1, name);
                    break;
                case >= 32 and <= 246:
                    value = b0 - 139;
                    i++;
                    break;
                case >= 247 and <= 250:
                    value = ((b0 - 247) * 256) + Need(table, data, i + 1, 1, name)[0] + 108;
                    i += 2;
                    break;
                case >= 251 and <= 254:
                    value = -((b0 - 251) * 256) - Need(table, data, i + 1, 1, name)[0] - 108;
                    i += 2;
                    break;
                default:
                    throw table.Error($"has the reserved byte {b0} in its {name}");
            }

            values.Add(value);
        }

        if (values.Count > 0)
        {
            throw table.Error($"has operands without an operator at the end of its {name}");
        }

        return new CffDict(entries);
    }

    /// <summary>The last entry with <paramref name="op"/>, if any.</summary>
    public bool TryGet(int op, out CffDictEntry entry)
    {
        for (var i = Entries.Count - 1; i >= 0; i--)
        {
            if (Entries[i].Operator == op)
            {
                entry = Entries[i];
                return true;
            }
        }

        entry = null!;
        return false;
    }

    private static ReadOnlySpan<byte> Need(FontTableReader table, ReadOnlySpan<byte> data, int at, int length, string name) =>
        at + length <= data.Length ? data.Slice(at, length) : throw table.Error($"has a number that runs past the end of its {name}");

    private static (double Value, int Next) ReadReal(FontTableReader table, ReadOnlySpan<byte> data, int at, string name)
    {
        var text = new StringBuilder();
        for (var i = at; i < data.Length; i++)
        {
            // Each byte's high nibble, then its low one.
            for (var shift = 4; shift >= 0; shift -= 4)
            {
                var nibble = (data[i] >> shift) & 0xF;
                switch (nibble)
                {
                    case <= 9:
                        text.Append((char)('0' + nibble));
                        break;
                    case 0xA:
                        text.Append('.');
                        break;
                    case 0xB:
                        text.Append('E');
                        break;
                    case 0xC:
                        text.Append("E-");
                        break;
                    case 0xD:
                        throw table.Error($"has a real number that isn't one in its {name}");
                    case 0xE:
                        text.Append('-');
                        break;
                    default:
                        return double.TryParse(text.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                            && double.IsFinite(value)
                            ? (value, i + 1)
                            : throw table.Error($"has a real number that isn't one in its {name}");
                }
            }
        }

        throw table.Error($"has a real number that doesn't end in its {name}");
    }
}
