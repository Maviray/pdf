namespace Maviray.Pdf.Fonts.Layout;

/// <summary>
/// The legacy <c>kern</c> table, Microsoft's version 0 (spec OT-01; P3.2 plan, ruling 12). Its subtables that are version
/// 0, horizontal, neither minimums nor cross-stream, and of format 0 are read; the others are stepped over. A format-0
/// subtable is stepped over by its length when that holds its pairs, and by its pairs' extent when the length is that
/// extent modulo 65,536, since the 16-bit length overflows past 10,922 pairs; any other length is damage, but for a
/// table's only subtable, whose length isn't checked. The values of the
/// subtables read add up, in order, and a subtable with the override bit replaces its pairs' sums.
/// </summary>
internal sealed class LegacyKerningTable
{
    private const ushort Horizontal = 0x0001;
    private const ushort Minimum = 0x0002;
    private const ushort CrossStream = 0x0004;
    private const ushort Override = 0x0008;

    private readonly uint[] _pairs;
    private readonly short[] _values;

    private LegacyKerningTable(uint[] pairs, short[] values)
    {
        _pairs = pairs;
        _values = values;
    }

    /// <returns>The table, or null for Apple's version 1, which isn't read.</returns>
    /// <exception cref="InvalidDataException">The table is damaged.</exception>
    public static LegacyKerningTable? Read(ReadOnlySpan<byte> kern)
    {
        var table = new FontTableReader(kern, "kern");
        var version = table.UInt16(0);
        if (version == 1)
        {
            return null;
        }

        if (version != 0)
        {
            throw table.Error($"has version {version}, which isn't 0");
        }

        var count = table.UInt16(2);
        var sums = new Dictionary<uint, int>();
        var position = 4;
        for (var i = 0; i < count; i++)
        {
            var subtableVersion = table.UInt16(position);
            var length = table.UInt16(position + 2);
            var coverage = table.UInt16(position + 4);
            if (coverage >> 8 != 0)
            {
                if (length < 6)
                {
                    throw table.Error($"has a subtable {i} of {length} bytes, shorter than its header");
                }

                _ = table.Slice(position, length);
                position += length;
                continue;
            }

            var pairCount = table.UInt16(position + 6);
            var pairs = position + 14;
            _ = table.Slice(pairs, 6 * pairCount);
            var read = subtableVersion == 0 && (coverage & (Horizontal | Minimum | CrossStream)) == Horizontal;
            var previous = -1L;
            for (var k = 0; k < pairCount && read; k++)
            {
                var record = pairs + (6 * k);
                var key = ((uint)table.UInt16(record) << 16) | table.UInt16(record + 2);
                if (key <= previous)
                {
                    throw table.Error($"has pair ({key >> 16}, {key & 0xFFFF}) in subtable {i} after ({previous >> 16}, {previous & 0xFFFF}), out of order");
                }

                previous = key;
                var value = table.Int16(record + 4);
                sums[key] = (coverage & Override) != 0 ? value : sums.GetValueOrDefault(key) + value;
            }

            // The length steps over a padded subtable, as fontTools reads it; an overflowed one, which past 10,922 pairs is
            // the extent modulo 65,536, is stepped over by the pairs' extent (P3.3 plan, ruling 9). A table's only subtable
            // needs no stepping, and its length isn't checked, as fontTools doesn't check it: fonts such as Open Sans and
            // Calibri set it wrong (the P3.3 review's finding 2).
            var extent = 14 + (6 * pairCount);
            if (count == 1)
            {
                position += extent;
            }
            else if (length >= extent)
            {
                _ = table.Slice(position, length);
                position += length;
            }
            else if (length == extent % 65536)
            {
                position += extent;
            }
            else
            {
                throw table.Error($"has a subtable {i} of length {length}, which fits neither its {pairCount} pairs' {extent} bytes nor their overflow");
            }
        }

        var keys = sums.Keys.Order().ToArray();
        return new LegacyKerningTable(keys, [.. keys.Select(key => (short)Math.Clamp(sums[key], short.MinValue, short.MaxValue))]);
    }

    /// <summary>The kerning of the pair, in font units, added to the left glyph's advance; 0 for a pair the table lacks.</summary>
    public short Adjustment(ushort left, ushort right)
    {
        var found = Array.BinarySearch(_pairs, ((uint)left << 16) | right);
        return found >= 0 ? _values[found] : (short)0;
    }
}
