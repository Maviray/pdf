namespace Maviray.Pdf.Fonts.Layout;

/// <summary>
/// A lookup of GSUB or GPOS as its lookup list gives it (spec OT-01): its index, its type behind any extension, its
/// flags, its mark filtering set (0 unless its flags use one), and its subtables' offsets from the table's start.
/// </summary>
internal readonly record struct LayoutLookup(int Index, ushort Type, ushort Flags, ushort MarkFilteringSet, int[] SubtableOffsets);
