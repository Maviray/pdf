namespace Maviray.Pdf.Fonts.Layout;

/// <summary>
/// What the library reads of GPOS (spec OT-01): the pair adjustment lookups of the <c>kern</c> feature, type 2 or type 9
/// extensions of it; lookups of other types are skipped. <see cref="HasKerning"/> says whether the feature is there at
/// all, which decides whether the legacy <c>kern</c> table is used (P3.2 plan, ruling 3).
/// </summary>
internal sealed class GlyphPositioningTable
{
    private const ushort PairAdjustment = 2;
    private const ushort Extension = 9;

    private GlyphPositioningTable(bool hasKerning, IReadOnlyList<PairAdjustmentLookup> kerningLookups)
    {
        HasKerning = hasKerning;
        KerningLookups = kerningLookups;
    }

    /// <summary>Whether a default language system of the scripts read names a <c>kern</c> feature.</summary>
    public bool HasKerning { get; }

    /// <summary>The <c>kern</c> feature's pair adjustment lookups, in the lookup list's order.</summary>
    public IReadOnlyList<PairAdjustmentLookup> KerningLookups { get; }

    /// <param name="gpos">The table's bytes.</param>
    /// <param name="definitions">GDEF, for the lookups' filters, or null without it.</param>
    /// <exception cref="InvalidDataException">The table is damaged.</exception>
    public static GlyphPositioningTable Read(ReadOnlySpan<byte> gpos, GlyphDefinitionTable? definitions)
    {
        var table = new FontTableReader(gpos, "GPOS", ReadBudget.For(gpos.Length));
        var indices = LayoutCommon.SelectLookups(table, "kern", out var hasKerning);
        var lookups = new List<PairAdjustmentLookup>();
        var subtablesRead = new Dictionary<int, IPairAdjustmentSubtable>();
        foreach (var index in indices)
        {
            var lookup = LayoutCommon.ReadLookup(table, index, Extension);
            if (lookup.Type != PairAdjustment)
            {
                continue;
            }

            var subtables = new IPairAdjustmentSubtable[lookup.SubtableOffsets.Length];
            for (var i = 0; i < subtables.Length; i++)
            {
                var offset = lookup.SubtableOffsets[i];
                if (!subtablesRead.TryGetValue(offset, out var subtable))
                {
                    subtablesRead[offset] = subtable = ReadPairSubtable(table, offset);
                }

                subtables[i] = subtable;
            }

            lookups.Add(new PairAdjustmentLookup(index, new LookupFilter(lookup.Flags, lookup.MarkFilteringSet, definitions), subtables));
        }

        return new GlyphPositioningTable(hasKerning, lookups);
    }

    /// <summary>The pair adjustment subtable at <paramref name="offset"/>, of format 1 or 2.</summary>
    /// <exception cref="InvalidDataException">The subtable is damaged.</exception>
    public static IPairAdjustmentSubtable ReadPairSubtable(FontTableReader table, int offset)
    {
        var format = table.UInt16(offset);
        return format switch
        {
            1 => PairSetSubtable.Read(table, offset),
            2 => ClassPairSubtable.Read(table, offset),
            _ => throw table.Error($"has a pair adjustment of format {format}, which isn't 1 or 2"),
        };
    }
}
