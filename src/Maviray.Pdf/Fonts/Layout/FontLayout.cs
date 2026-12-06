using System.Collections.ObjectModel;

namespace Maviray.Pdf.Fonts.Layout;

/// <summary>
/// A font's layout tables, as the library shapes with them (spec OT-01 and KL-03; P3.2 plan, rulings 3 and 13): GDEF,
/// then GSUB and GPOS with it, then the legacy <c>kern</c> table when GPOS has no <c>kern</c> feature. A table that can't
/// be read is ignored as a whole, and named in <see cref="IgnoredTables"/>; without GDEF the lookups' flags ignore
/// nothing. Only <see cref="InvalidDataException"/> is caught: anything else is a bug, and escapes. A layout is shared by
/// every document that uses its font, so its lists are read-only, even through a cast.
/// </summary>
internal sealed class FontLayout
{
    private FontLayout(
        GlyphDefinitionTable? glyphDefinitions,
        IReadOnlyList<PairAdjustmentLookup> kerningLookups,
        LegacyKerningTable? legacyKerning,
        IReadOnlyList<LigatureLookup> ligatureLookups,
        IReadOnlyList<string> ignoredTables)
    {
        GlyphDefinitions = glyphDefinitions;
        KerningLookups = new ReadOnlyCollection<PairAdjustmentLookup>([.. kerningLookups]);
        LegacyKerning = legacyKerning;
        LigatureLookups = new ReadOnlyCollection<LigatureLookup>([.. ligatureLookups]);
        IgnoredTables = new ReadOnlyCollection<string>([.. ignoredTables]);
    }

    /// <summary>GDEF, or null when the font has none or it can't be read.</summary>
    public GlyphDefinitionTable? GlyphDefinitions { get; }

    /// <summary>GPOS's <c>kern</c> lookups, in the lookup list's order.</summary>
    public IReadOnlyList<PairAdjustmentLookup> KerningLookups { get; }

    /// <summary>The legacy <c>kern</c> table, when it is used: only when GPOS has no <c>kern</c> feature.</summary>
    public LegacyKerningTable? LegacyKerning { get; }

    /// <summary>GSUB's <c>liga</c> lookups, in the lookup list's order.</summary>
    public IReadOnlyList<LigatureLookup> LigatureLookups { get; }

    /// <summary>The tags of the tables that couldn't be read, in the order GDEF, GSUB, GPOS, <c>kern</c>.</summary>
    public IReadOnlyList<string> IgnoredTables { get; }

    /// <summary>Reads the layout tables of <paramref name="font"/>, ignoring each that can't be read.</summary>
    public static FontLayout Read(TrueTypeFont font)
    {
        ArgumentNullException.ThrowIfNull(font);
        var ignored = new List<string>();

        GlyphDefinitionTable? definitions = null;
        if (font.TryGetTable("GDEF", out var gdef))
        {
            try
            {
                definitions = GlyphDefinitionTable.Read(gdef);
            }
            catch (InvalidDataException)
            {
                ignored.Add("GDEF");
            }
        }

        IReadOnlyList<LigatureLookup> ligatures = [];
        if (font.TryGetTable("GSUB", out var gsub))
        {
            try
            {
                ligatures = GlyphSubstitutionTable.Read(gsub, definitions, font.GlyphCount).LigatureLookups;
            }
            catch (InvalidDataException)
            {
                ignored.Add("GSUB");
            }
        }

        IReadOnlyList<PairAdjustmentLookup> kerning = [];
        var gposKerns = false;
        if (font.TryGetTable("GPOS", out var gpos))
        {
            try
            {
                var positioning = GlyphPositioningTable.Read(gpos, definitions);
                kerning = positioning.KerningLookups;
                gposKerns = positioning.HasKerning;
            }
            catch (InvalidDataException)
            {
                ignored.Add("GPOS");
            }
        }

        LegacyKerningTable? legacy = null;
        if (!gposKerns && font.TryGetTable("kern", out var kern))
        {
            try
            {
                legacy = LegacyKerningTable.Read(kern);
            }
            catch (InvalidDataException)
            {
                ignored.Add("kern");
            }
        }

        return new FontLayout(definitions, kerning, legacy, ligatures, ignored);
    }
}
