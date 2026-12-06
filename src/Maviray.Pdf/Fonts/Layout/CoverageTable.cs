namespace Maviray.Pdf.Fonts.Layout;

/// <summary>
/// An OpenType coverage table: the glyphs a subtable applies to, each with its coverage index (spec OT-01 and OT-02).
/// Format 1 lists the glyphs, and format 2 lists ranges, which are kept as ranges, so a wide range costs nothing. Every
/// check runs when it is read (P3.2 plan, ruling 4): the glyphs and ranges rise strictly, and each range's start index
/// counts the glyphs before it.
/// </summary>
internal sealed class CoverageTable
{
    // Format 1 keeps its glyphs; format 2 keeps each range's start, end and start index.
    private readonly ushort[] _glyphs;
    private readonly ushort[] _rangeStarts;
    private readonly ushort[] _rangeEnds;
    private readonly ushort[] _rangeIndices;

    private CoverageTable(ushort[] glyphs, ushort[] rangeStarts, ushort[] rangeEnds, ushort[] rangeIndices, int count)
    {
        _glyphs = glyphs;
        _rangeStarts = rangeStarts;
        _rangeEnds = rangeEnds;
        _rangeIndices = rangeIndices;
        Count = count;
    }

    /// <summary>The number of glyphs covered.</summary>
    public int Count { get; }

    /// <summary>Reads the coverage at <paramref name="offset"/> in <paramref name="table"/>.</summary>
    /// <exception cref="InvalidDataException">The coverage is damaged.</exception>
    public static CoverageTable Read(FontTableReader table, int offset)
    {
        var format = table.UInt16(offset);
        var count = table.UInt16(offset + 2);
        table.Spend(count + ReadBudget.Structure);
        switch (format)
        {
            case 1:
                var glyphs = new ushort[count];
                for (var i = 0; i < count; i++)
                {
                    glyphs[i] = table.UInt16(offset + 4 + (2 * i));
                    if (i > 0 && glyphs[i] <= glyphs[i - 1])
                    {
                        throw table.Error($"has a coverage whose glyphs don't rise: {glyphs[i]} after {glyphs[i - 1]}");
                    }
                }

                return new CoverageTable(glyphs, [], [], [], count);

            case 2:
                var starts = new ushort[count];
                var ends = new ushort[count];
                var indices = new ushort[count];
                var covered = 0;
                for (var i = 0; i < count; i++)
                {
                    var record = offset + 4 + (6 * i);
                    starts[i] = table.UInt16(record);
                    ends[i] = table.UInt16(record + 2);
                    var startIndex = indices[i] = table.UInt16(record + 4);
                    if (starts[i] > ends[i])
                    {
                        throw table.Error($"has a coverage range from glyph {starts[i]} to {ends[i]}, which ends before it starts");
                    }

                    if (i > 0 && starts[i] <= ends[i - 1])
                    {
                        throw table.Error($"has a coverage range from glyph {starts[i]}, which doesn't follow the range that ends at {ends[i - 1]}");
                    }

                    if (startIndex != covered)
                    {
                        throw table.Error($"has a coverage range from glyph {starts[i]} with start index {startIndex}, where {covered} glyphs come before it");
                    }

                    covered += ends[i] - starts[i] + 1;
                }

                return new CoverageTable([], starts, ends, indices, covered);

            default:
                throw table.Error($"has a coverage of format {format}, which isn't 1 or 2");
        }
    }

    /// <summary>The glyph's coverage index, or −1 when the coverage doesn't hold it.</summary>
    public int IndexOf(ushort glyph)
    {
        if (_rangeStarts.Length == 0)
        {
            var found = Array.BinarySearch(_glyphs, glyph);
            return found >= 0 ? found : -1;
        }

        // The first range that ends at or after the glyph is the only one that can hold it.
        int low = 0, high = _rangeEnds.Length - 1;
        while (low <= high)
        {
            var middle = (low + high) >>> 1;
            if (_rangeEnds[middle] < glyph)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        if (low == _rangeEnds.Length || _rangeStarts[low] > glyph)
        {
            return -1;
        }

        return _rangeIndices[low] + (glyph - _rangeStarts[low]);
    }
}
