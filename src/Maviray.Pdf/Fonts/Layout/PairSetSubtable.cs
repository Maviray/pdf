namespace Maviray.Pdf.Fonts.Layout;

/// <summary>
/// A format-1 pair adjustment: for each glyph of its coverage, a pair set of second glyphs, each with its value records
/// (spec OT-01). It applies when the first glyph's set lists the second (P3.2 plan, ruling 8). A pair set that several
/// glyphs share, at one offset, is read once. Only the advances are kept.
/// </summary>
internal sealed class PairSetSubtable : IPairAdjustmentSubtable
{
    private readonly CoverageTable _coverage;
    private readonly int[] _setStarts;
    private readonly int[] _setEnds;
    private readonly ushort[] _secondGlyphs;
    private readonly short[] _firstAdvances;
    private readonly short[] _secondAdvances;

    private PairSetSubtable(CoverageTable coverage, int[] setStarts, int[] setEnds, ushort[] secondGlyphs, short[] firstAdvances, short[] secondAdvances)
    {
        _coverage = coverage;
        _setStarts = setStarts;
        _setEnds = setEnds;
        _secondGlyphs = secondGlyphs;
        _firstAdvances = firstAdvances;
        _secondAdvances = secondAdvances;
    }

    /// <exception cref="InvalidDataException">The subtable is damaged.</exception>
    public static PairSetSubtable Read(FontTableReader table, int offset)
    {
        table.Spend(ReadBudget.Structure);
        var coverage = CoverageTable.Read(table, offset + table.UInt16(offset + 2));
        var valueFormat1 = table.UInt16(offset + 4);
        var valueFormat2 = table.UInt16(offset + 6);
        var setCount = table.UInt16(offset + 8);
        if (setCount != coverage.Count)
        {
            throw table.Error($"has a pair adjustment with {setCount} pair sets for the {coverage.Count} glyphs of its coverage");
        }

        table.Spend(setCount);
        var size1 = ValueFormat.Size(valueFormat1);
        var recordSize = 2 + size1 + ValueFormat.Size(valueFormat2);
        var advance1 = ValueFormat.AdvanceOffset(valueFormat1);
        var advance2 = ValueFormat.AdvanceOffset(valueFormat2);
        var starts = new int[setCount];
        var ends = new int[setCount];
        var secondGlyphs = new List<ushort>();
        var firstAdvances = new List<short>();
        var secondAdvances = new List<short>();
        var setsRead = new Dictionary<int, (int Start, int End)>();
        for (var i = 0; i < setCount; i++)
        {
            var set = offset + table.UInt16(offset + 10 + (2 * i));
            if (!setsRead.TryGetValue(set, out var range))
            {
                var count = table.UInt16(set);
                table.Spend(count);
                var start = secondGlyphs.Count;
                for (var k = 0; k < count; k++)
                {
                    var record = set + 2 + (k * recordSize);
                    _ = table.Slice(record, recordSize);
                    var second = table.UInt16(record);
                    if (k > 0 && second <= secondGlyphs[^1])
                    {
                        throw table.Error($"has a pair set whose second glyphs don't rise: {second} after {secondGlyphs[^1]}");
                    }

                    secondGlyphs.Add(second);
                    if (advance1 >= 0)
                    {
                        firstAdvances.Add(table.Int16(record + 2 + advance1));
                    }

                    if (advance2 >= 0)
                    {
                        secondAdvances.Add(table.Int16(record + 2 + size1 + advance2));
                    }
                }

                range = (start, secondGlyphs.Count);
                setsRead[set] = range;
            }

            (starts[i], ends[i]) = range;
        }

        return new PairSetSubtable(coverage, starts, ends, [.. secondGlyphs], [.. firstAdvances], [.. secondAdvances]);
    }

    public bool TryGetAdjustment(ushort first, ushort second, out short firstAdvance, out short secondAdvance)
    {
        firstAdvance = 0;
        secondAdvance = 0;
        var index = _coverage.IndexOf(first);
        if (index < 0)
        {
            return false;
        }

        var found = Array.BinarySearch(_secondGlyphs, _setStarts[index], _setEnds[index] - _setStarts[index], second);
        if (found < 0)
        {
            return false;
        }

        firstAdvance = _firstAdvances.Length > 0 ? _firstAdvances[found] : (short)0;
        secondAdvance = _secondAdvances.Length > 0 ? _secondAdvances[found] : (short)0;
        return true;
    }
}
