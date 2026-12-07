namespace Maviray.Pdf.Fonts.Layout;

/// <summary>
/// A ligature substitution subtable, format 1 (spec OT-01): for each glyph of its coverage, a set of ligatures that start
/// with it, in the font's order. A ligature of more than 16 components is skipped (OT-02's bound), and a set that several
/// glyphs share, at one offset, is read once.
/// </summary>
internal sealed class LigatureSubtable
{
    /// <summary>The most components a ligature may have and still form.</summary>
    public const int MaximumComponents = 16;

    private readonly CoverageTable _coverage;
    private readonly int[] _setStarts;
    private readonly int[] _setEnds;
    private readonly ushort[] _ligatures;
    private readonly int[] _componentStarts;
    private readonly byte[] _componentCounts;
    private readonly ushort[] _components;

    private LigatureSubtable(
        CoverageTable coverage,
        int[] setStarts,
        int[] setEnds,
        ushort[] ligatures,
        int[] componentStarts,
        byte[] componentCounts,
        ushort[] components)
    {
        _coverage = coverage;
        _setStarts = setStarts;
        _setEnds = setEnds;
        _ligatures = ligatures;
        _componentStarts = componentStarts;
        _componentCounts = componentCounts;
        _components = components;
    }

    /// <param name="table">The GSUB table.</param>
    /// <param name="offset">The subtable's offset in it.</param>
    /// <param name="glyphCount">The font's glyph count, which a ligature glyph must be below.</param>
    /// <exception cref="InvalidDataException">The subtable is damaged.</exception>
    public static LigatureSubtable Read(FontTableReader table, int offset, int glyphCount)
    {
        table.Spend(ReadBudget.Structure);
        var format = table.UInt16(offset);
        if (format != 1)
        {
            throw table.Error($"has a ligature substitution of format {format}, which isn't 1");
        }

        var coverage = CoverageTable.Read(table, offset + table.UInt16(offset + 2));
        var setCount = table.UInt16(offset + 4);
        if (setCount != coverage.Count)
        {
            throw table.Error($"has a ligature substitution with {setCount} ligature sets for the {coverage.Count} glyphs of its coverage");
        }

        table.Spend(setCount);
        var setStarts = new int[setCount];
        var setEnds = new int[setCount];
        var ligatures = new List<ushort>();
        var componentStarts = new List<int>();
        var componentCounts = new List<byte>();
        var components = new List<ushort>();
        var setsRead = new Dictionary<int, (int Start, int End)>();
        for (var i = 0; i < setCount; i++)
        {
            var set = offset + table.UInt16(offset + 6 + (2 * i));
            if (!setsRead.TryGetValue(set, out var range))
            {
                var count = table.UInt16(set);
                table.Spend(count);
                var start = ligatures.Count;
                for (var k = 0; k < count; k++)
                {
                    var ligature = set + table.UInt16(set + 2 + (2 * k));
                    var glyph = table.UInt16(ligature);
                    var componentCount = table.UInt16(ligature + 2);
                    if (glyph >= glyphCount)
                    {
                        throw table.Error($"makes ligature glyph {glyph}, past the font's {glyphCount} glyphs");
                    }

                    if (componentCount == 0)
                    {
                        throw table.Error($"has a ligature of 0 components, making glyph {glyph}");
                    }

                    table.Spend(componentCount);
                    _ = table.Slice(ligature + 4, 2 * (componentCount - 1));
                    if (componentCount > MaximumComponents)
                    {
                        continue;
                    }

                    ligatures.Add(glyph);
                    componentStarts.Add(components.Count);
                    componentCounts.Add((byte)componentCount);
                    for (var c = 1; c < componentCount; c++)
                    {
                        components.Add(table.UInt16(ligature + 4 + (2 * (c - 1))));
                    }
                }

                range = (start, ligatures.Count);
                setsRead[set] = range;
            }

            (setStarts[i], setEnds[i]) = range;
        }

        return new LigatureSubtable(coverage, setStarts, setEnds, [.. ligatures], [.. componentStarts], [.. componentCounts], [.. components]);
    }

    /// <summary>How many ligatures it holds: the most it may try for one glyph.</summary>
    public int LigatureCount => _ligatures.Length;

    /// <summary>Whether a ligature of the subtable can start with <paramref name="glyph"/>.</summary>
    public bool Covers(ushort glyph) => _coverage.IndexOf(glyph) >= 0;

    /// <summary>
    /// The first ligature, in the font's order, whose components are the glyphs from <paramref name="glyphs"/>[0], and how
    /// many it takes.
    /// </summary>
    public bool TryMatch(ReadOnlySpan<ushort> glyphs, out ushort ligature, out int length)
    {
        ligature = 0;
        length = 0;
        if (glyphs.IsEmpty)
        {
            return false;
        }

        var index = _coverage.IndexOf(glyphs[0]);
        if (index < 0)
        {
            return false;
        }

        for (var candidate = _setStarts[index]; candidate < _setEnds[index]; candidate++)
        {
            var count = _componentCounts[candidate];
            if (count <= glyphs.Length && glyphs[1..count].SequenceEqual(_components.AsSpan(_componentStarts[candidate], count - 1)))
            {
                ligature = _ligatures[candidate];
                length = count;
                return true;
            }
        }

        return false;
    }
}
