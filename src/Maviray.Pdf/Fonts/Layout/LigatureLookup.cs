namespace Maviray.Pdf.Fonts.Layout;

/// <summary>
/// A GSUB ligature substitution lookup of the <c>liga</c> feature (spec OT-01 and KL-02; P3.2 plan, ruling 9). Its first
/// subtable with a matching ligature decides. A ligature takes consecutive glyphs only, and only glyphs the lookup's
/// flags don't ignore: ligatures skip nothing, so a mark between two letters keeps them apart.
/// </summary>
internal sealed class LigatureLookup
{
    private readonly LigatureSubtable[] _subtables;

    public LigatureLookup(int index, LookupFilter filter, LigatureSubtable[] subtables)
    {
        Index = index;
        Filter = filter;
        _subtables = subtables;
    }

    /// <summary>The lookup's index in GSUB's lookup list.</summary>
    public int Index { get; }

    /// <summary>The glyphs the lookup's flags ignore, which a ligature never takes.</summary>
    public LookupFilter Filter { get; }

    /// <summary>
    /// The ligature that forms from <paramref name="glyphs"/>[0], and how many glyphs it takes, from 1 to 16.
    /// </summary>
    public bool TryMatch(ReadOnlySpan<ushort> glyphs, out ushort ligature, out int length)
    {
        ligature = 0;
        length = 0;

        // Most glyphs start no ligature, so the glyphs after one are looked at only where a subtable covers it (P3.5
        // plan, Task 6a).
        var covered = false;
        for (var s = 0; s < _subtables.Length && !covered && !glyphs.IsEmpty; s++)
        {
            covered = _subtables[s].Covers(glyphs[0]);
        }

        if (!covered)
        {
            return false;
        }

        // The glyphs a ligature may take: those before the first that the flags ignore, and no more than 16.
        var usable = 0;
        var limit = Math.Min(glyphs.Length, LigatureSubtable.MaximumComponents);
        while (usable < limit && !Filter.Ignores(glyphs[usable]))
        {
            usable++;
        }

        foreach (var subtable in _subtables)
        {
            if (subtable.TryMatch(glyphs[..usable], out ligature, out length))
            {
                return true;
            }
        }

        return false;
    }
}
