namespace Maviray.Pdf.Fonts.Layout;

/// <summary>
/// An OpenType class definition table: a class for each glyph it names, and 0 for every other glyph (spec OT-01 and
/// OT-02). Format 1 gives the classes of consecutive glyphs, and format 2 the classes of ranges, which are kept as
/// ranges. Every check runs when it is read (P3.2 plan, ruling 4): the ranges rise strictly, and no glyph lies past
/// 65,535.
/// </summary>
internal sealed class ClassDefinitionTable
{
    // Format 1 keeps its first glyph and its classes; format 2 keeps each range's start, end and class.
    private readonly ushort _startGlyph;
    private readonly ushort[] _classes;
    private readonly ushort[] _rangeStarts;
    private readonly ushort[] _rangeEnds;
    private readonly ushort[] _rangeClasses;

    private ClassDefinitionTable(ushort startGlyph, ushort[] classes, ushort[] rangeStarts, ushort[] rangeEnds, ushort[] rangeClasses)
    {
        _startGlyph = startGlyph;
        _classes = classes;
        _rangeStarts = rangeStarts;
        _rangeEnds = rangeEnds;
        _rangeClasses = rangeClasses;
        HighestClass = classes.Concat(rangeClasses).DefaultIfEmpty().Max();
    }

    /// <summary>A definition that gives every glyph class 0, as an offset of 0 does.</summary>
    public static ClassDefinitionTable Empty { get; } = new(0, [], [], [], []);

    /// <summary>The highest class the definition gives any glyph.</summary>
    public ushort HighestClass { get; }

    /// <summary>Reads the class definition at <paramref name="offset"/> in <paramref name="table"/>.</summary>
    /// <exception cref="InvalidDataException">The class definition is damaged.</exception>
    public static ClassDefinitionTable Read(FontTableReader table, int offset)
    {
        var format = table.UInt16(offset);
        switch (format)
        {
            case 1:
                var startGlyph = table.UInt16(offset + 2);
                var count = table.UInt16(offset + 4);
                if (count > 0 && startGlyph + count - 1 > ushort.MaxValue)
                {
                    throw table.Error($"has a class definition of {count} glyphs from glyph {startGlyph}, past glyph 65535");
                }

                table.Spend(count + ReadBudget.Structure);
                var classes = new ushort[count];
                for (var i = 0; i < count; i++)
                {
                    classes[i] = table.UInt16(offset + 6 + (2 * i));
                }

                return new ClassDefinitionTable(startGlyph, classes, [], [], []);

            case 2:
                var rangeCount = table.UInt16(offset + 2);
                table.Spend(rangeCount + ReadBudget.Structure);
                var starts = new ushort[rangeCount];
                var ends = new ushort[rangeCount];
                var rangeClasses = new ushort[rangeCount];
                for (var i = 0; i < rangeCount; i++)
                {
                    var record = offset + 4 + (6 * i);
                    starts[i] = table.UInt16(record);
                    ends[i] = table.UInt16(record + 2);
                    rangeClasses[i] = table.UInt16(record + 4);
                    if (starts[i] > ends[i])
                    {
                        throw table.Error($"has a class range from glyph {starts[i]} to {ends[i]}, which ends before it starts");
                    }

                    if (i > 0 && starts[i] <= ends[i - 1])
                    {
                        throw table.Error($"has a class range from glyph {starts[i]}, which doesn't follow the range that ends at {ends[i - 1]}");
                    }
                }

                return new ClassDefinitionTable(0, [], starts, ends, rangeClasses);

            default:
                throw table.Error($"has a class definition of format {format}, which isn't 1 or 2");
        }
    }

    /// <summary>
    /// Every glyph's class, from glyph 0 to the highest the definition names, so a hot path reads it without a search
    /// (P3.5 plan, Task 6a). It holds at most 65,536 classes.
    /// </summary>
    public ushort[] ToArray()
    {
        if (_rangeStarts.Length == 0)
        {
            // A format 1 definition of no glyph is valid wherever it starts, and names none (the P3.5 review's Critical 1).
            if (_classes.Length == 0)
            {
                return [];
            }

            var classes = new ushort[_startGlyph + _classes.Length];
            _classes.CopyTo(classes, _startGlyph);
            return classes;
        }

        var array = new ushort[_rangeEnds[^1] + 1];
        for (var r = 0; r < _rangeStarts.Length; r++)
        {
            array.AsSpan(_rangeStarts[r], _rangeEnds[r] - _rangeStarts[r] + 1).Fill(_rangeClasses[r]);
        }

        return array;
    }

    /// <summary>The glyph's class: 0 when the definition doesn't name it.</summary>
    public ushort ClassOf(ushort glyph)
    {
        if (_rangeStarts.Length == 0)
        {
            var index = glyph - _startGlyph;
            return index >= 0 && index < _classes.Length ? _classes[index] : (ushort)0;
        }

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

        return low < _rangeEnds.Length && _rangeStarts[low] <= glyph ? _rangeClasses[low] : (ushort)0;
    }
}
