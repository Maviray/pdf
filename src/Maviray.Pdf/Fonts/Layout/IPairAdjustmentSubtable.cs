namespace Maviray.Pdf.Fonts.Layout;

/// <summary>A GPOS pair adjustment subtable, of format 1 or 2 (spec OT-01).</summary>
internal interface IPairAdjustmentSubtable
{
    /// <summary>
    /// Whether the subtable applies to the pair (P3.2 plan, ruling 8), and if it does, the advances it adds to each glyph,
    /// in font units.
    /// </summary>
    bool TryGetAdjustment(ushort first, ushort second, out short firstAdvance, out short secondAdvance);
}
