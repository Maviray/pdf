namespace Maviray.Pdf.Fonts.Cff;

/// <summary>
/// A CFF INDEX: a count, an offset size from 1 to 4, and count + 1 offsets that bound each item's data (spec CF-01;
/// P3.24 plan, ruling 4). The offsets start at 1, never fall, and the data they bound ends inside the table. Each
/// item's place is kept as a position in the table.
/// </summary>
internal sealed class CffIndex
{
    private readonly int[] _offsets;

    private CffIndex(int[] offsets, int count, int end)
    {
        _offsets = offsets;
        Count = count;
        End = end;
    }

    /// <summary>The number of items.</summary>
    public int Count { get; }

    /// <summary>The position in the table just after the INDEX.</summary>
    public int End { get; }

    /// <summary>Reads the INDEX at <paramref name="offset"/>, spending count + 1 from the reader's budget.</summary>
    /// <param name="table">The <c>CFF </c> table.</param>
    /// <param name="offset">Where the INDEX starts.</param>
    /// <param name="part">The INDEX's name in messages, such as "Name" or "CharStrings".</param>
    /// <exception cref="InvalidDataException">The INDEX is damaged.</exception>
    public static CffIndex Read(FontTableReader table, int offset, string part)
    {
        var count = table.UInt16(offset);
        if (count == 0)
        {
            return new CffIndex([], 0, offset + 2);
        }

        var offSize = table.Slice(offset + 2, 1)[0];
        if (offSize is < 1 or > 4)
        {
            throw table.Error($"has a {part} INDEX whose offset size is {offSize}, not 1 to 4");
        }

        table.Spend(count + 1L);
        var array = offset + 3;
        var data = array + ((count + 1L) * offSize) - 1; // offsets count from 1, at the data's first byte
        var offsets = new int[count + 1];
        var previous = 0L;
        for (var i = 0; i <= count; i++)
        {
            var raw = ReadOffset(table.Slice(array + (i * offSize), offSize));
            if (i == 0 && raw != 1)
            {
                throw table.Error($"has a {part} INDEX whose first offset is {raw}, not 1");
            }

            if (raw < previous)
            {
                throw table.Error($"has a {part} INDEX whose offset {i} ({raw}) is less than the one before ({previous})");
            }

            if (data + raw > table.Length)
            {
                throw table.Error($"has a {part} INDEX whose data runs past the table's end");
            }

            offsets[i] = (int)(data + raw);
            previous = raw;
        }

        return new CffIndex(offsets, count, offsets[count]);
    }

    /// <summary>The position and length of item <paramref name="index"/> in the table.</summary>
    public (int Start, int Length) RangeOf(int index) => (_offsets[index], _offsets[index + 1] - _offsets[index]);

    private static long ReadOffset(ReadOnlySpan<byte> bytes)
    {
        var value = 0L;
        foreach (var b in bytes)
        {
            value = (value << 8) | b;
        }

        return value;
    }
}
