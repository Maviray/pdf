namespace Maviray.Pdf.Fonts.Layout;

/// <summary>
/// What the library reads of GSUB (spec OT-01): the ligature substitution lookups of the <c>liga</c> feature, type 4 or
/// type 7 extensions of it; lookups of other types are skipped. A subtable that several lookups share is read once, but
/// each lookup that shares it pays for its ligatures, since matching may try them all at each glyph, in each lookup: so
/// matching stays linear in the table's size (OT-02; the P3.4 review's Critical 1).
/// </summary>
internal sealed class GlyphSubstitutionTable
{
    private const ushort LigatureSubstitution = 4;
    private const ushort Extension = 7;

    private GlyphSubstitutionTable(IReadOnlyList<LigatureLookup> ligatureLookups) => LigatureLookups = ligatureLookups;

    /// <summary>The <c>liga</c> feature's ligature lookups, in the lookup list's order.</summary>
    public IReadOnlyList<LigatureLookup> LigatureLookups { get; }

    /// <param name="gsub">The table's bytes.</param>
    /// <param name="definitions">GDEF, for the lookups' filters, or null without it.</param>
    /// <param name="glyphCount">The font's glyph count, which a ligature glyph must be below.</param>
    /// <exception cref="InvalidDataException">The table is damaged.</exception>
    public static GlyphSubstitutionTable Read(ReadOnlySpan<byte> gsub, GlyphDefinitionTable? definitions, int glyphCount)
    {
        var table = new FontTableReader(gsub, "GSUB", ReadBudget.For(gsub.Length));
        var lookups = new List<LigatureLookup>();
        var subtablesRead = new Dictionary<int, LigatureSubtable>();
        foreach (var index in LayoutCommon.SelectLookups(table, "liga", out _))
        {
            var lookup = LayoutCommon.ReadLookup(table, index, Extension);
            if (lookup.Type != LigatureSubstitution)
            {
                continue;
            }

            var subtables = new LigatureSubtable[lookup.SubtableOffsets.Length];
            for (var i = 0; i < subtables.Length; i++)
            {
                var offset = lookup.SubtableOffsets[i];
                if (!subtablesRead.TryGetValue(offset, out var subtable))
                {
                    subtablesRead[offset] = subtable = ReadLigatureSubtable(table, offset, glyphCount);
                }
                else
                {
                    table.Spend(subtable.LigatureCount);
                }

                subtables[i] = subtable;
            }

            lookups.Add(new LigatureLookup(index, new LookupFilter(lookup.Flags, lookup.MarkFilteringSet, definitions), subtables));
        }

        return new GlyphSubstitutionTable(lookups);
    }

    /// <summary>The ligature substitution subtable at <paramref name="offset"/>.</summary>
    /// <exception cref="InvalidDataException">The subtable is damaged.</exception>
    public static LigatureSubtable ReadLigatureSubtable(FontTableReader table, int offset, int glyphCount) =>
        LigatureSubtable.Read(table, offset, glyphCount);
}
