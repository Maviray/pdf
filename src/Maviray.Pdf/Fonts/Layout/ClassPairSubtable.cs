namespace Maviray.Pdf.Fonts.Layout;

/// <summary>
/// A format-2 pair adjustment: value records for each pair of a first glyph's class and a second glyph's class (spec
/// OT-01). It applies whenever its coverage holds the first glyph, even where the classes give the pair 0 (P3.2 plan,
/// ruling 8). Only the advances are kept, and only when the value formats have them, so a matrix without values holds
/// nothing, however many classes it names.
/// </summary>
internal sealed class ClassPairSubtable : IPairAdjustmentSubtable
{
    private readonly CoverageTable _coverage;
    private readonly ClassDefinitionTable _firstClasses;
    private readonly ClassDefinitionTable _secondClasses;
    private readonly int _secondClassCount;
    private readonly short[] _firstAdvances;
    private readonly short[] _secondAdvances;

    private ClassPairSubtable(
        CoverageTable coverage,
        ClassDefinitionTable firstClasses,
        ClassDefinitionTable secondClasses,
        int secondClassCount,
        short[] firstAdvances,
        short[] secondAdvances)
    {
        _coverage = coverage;
        _firstClasses = firstClasses;
        _secondClasses = secondClasses;
        _secondClassCount = secondClassCount;
        _firstAdvances = firstAdvances;
        _secondAdvances = secondAdvances;
    }

    /// <exception cref="InvalidDataException">The subtable is damaged.</exception>
    public static ClassPairSubtable Read(FontTableReader table, int offset)
    {
        table.Spend(ReadBudget.Structure);
        var coverage = CoverageTable.Read(table, offset + table.UInt16(offset + 2));
        var valueFormat1 = table.UInt16(offset + 4);
        var valueFormat2 = table.UInt16(offset + 6);
        var firstClasses = ClassDefinitionTable.Read(table, offset + table.UInt16(offset + 8));
        var secondClasses = ClassDefinitionTable.Read(table, offset + table.UInt16(offset + 10));
        var class1Count = table.UInt16(offset + 12);
        var class2Count = table.UInt16(offset + 14);
        if (firstClasses.HighestClass >= class1Count)
        {
            throw table.Error($"gives a first glyph class {firstClasses.HighestClass} in a pair adjustment of {class1Count} first classes");
        }

        if (secondClasses.HighestClass >= class2Count)
        {
            throw table.Error($"gives a second glyph class {secondClasses.HighestClass} in a pair adjustment of {class2Count} second classes");
        }

        var size1 = ValueFormat.Size(valueFormat1);
        var recordSize = size1 + ValueFormat.Size(valueFormat2);
        var entries = (long)class1Count * class2Count;
        var records = offset + 16;
        if (entries * recordSize > table.Length - records)
        {
            throw table.Error($"has {entries} class pair records of {recordSize} bytes, which run past its end");
        }

        var advance1 = ValueFormat.AdvanceOffset(valueFormat1);
        var advance2 = ValueFormat.AdvanceOffset(valueFormat2);
        if (advance1 < 0 && advance2 < 0)
        {
            return new ClassPairSubtable(coverage, firstClasses, secondClasses, class2Count, [], []);
        }

        // The records' bytes hold at least two per entry, so the advances kept take no more than the bytes do.
        table.Spend(entries);
        var firstAdvances = advance1 < 0 ? [] : new short[entries];
        var secondAdvances = advance2 < 0 ? [] : new short[entries];
        for (var entry = 0; entry < entries; entry++)
        {
            var record = records + (entry * recordSize);
            if (advance1 >= 0)
            {
                firstAdvances[entry] = table.Int16(record + advance1);
            }

            if (advance2 >= 0)
            {
                secondAdvances[entry] = table.Int16(record + size1 + advance2);
            }
        }

        return new ClassPairSubtable(coverage, firstClasses, secondClasses, class2Count, firstAdvances, secondAdvances);
    }

    public bool TryGetAdjustment(ushort first, ushort second, out short firstAdvance, out short secondAdvance)
    {
        firstAdvance = 0;
        secondAdvance = 0;
        if (_coverage.IndexOf(first) < 0)
        {
            return false;
        }

        var entry = (_firstClasses.ClassOf(first) * _secondClassCount) + _secondClasses.ClassOf(second);
        firstAdvance = _firstAdvances.Length > 0 ? _firstAdvances[entry] : (short)0;
        secondAdvance = _secondAdvances.Length > 0 ? _secondAdvances[entry] : (short)0;
        return true;
    }
}
