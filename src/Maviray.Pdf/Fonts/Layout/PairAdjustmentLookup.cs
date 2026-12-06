namespace Maviray.Pdf.Fonts.Layout;

/// <summary>
/// A GPOS pair adjustment lookup of the <c>kern</c> feature (spec OT-01 and KL-02): its subtables, of which the first that
/// applies decides, and the filter of its flags, which P3.3 uses to skip glyphs.
/// </summary>
internal sealed class PairAdjustmentLookup
{
    private readonly IPairAdjustmentSubtable[] _subtables;

    public PairAdjustmentLookup(int index, LookupFilter filter, IPairAdjustmentSubtable[] subtables)
    {
        Index = index;
        Filter = filter;
        _subtables = subtables;
    }

    /// <summary>The lookup's index in GPOS's lookup list.</summary>
    public int Index { get; }

    /// <summary>The glyphs the lookup's flags skip when its pairs are matched.</summary>
    public LookupFilter Filter { get; }

    /// <summary>
    /// Whether one of the subtables applies to the pair, and if one does, the advances the first that applies adds to each
    /// glyph, in font units.
    /// </summary>
    public bool TryGetAdjustment(ushort first, ushort second, out short firstAdvance, out short secondAdvance)
    {
        foreach (var subtable in _subtables)
        {
            if (subtable.TryGetAdjustment(first, second, out firstAdvance, out secondAdvance))
            {
                return true;
            }
        }

        firstAdvance = 0;
        secondAdvance = 0;
        return false;
    }
}
