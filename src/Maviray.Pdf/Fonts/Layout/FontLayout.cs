using System.Collections.Concurrent;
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
    /// <summary>The most pairs <see cref="PairKerning"/> keeps: the cache is shared by every document that uses the font.</summary>
    public const int PairCacheLimit = 65_536;

    private readonly ConcurrentDictionary<uint, (int First, int Second)> _pairs = new();
    private int _cachedPairs;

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

    /// <summary>The pairs <see cref="PairKerning"/> keeps.</summary>
    public int CachedPairs => Volatile.Read(ref _cachedPairs);

    /// <summary>
    /// The advances every <c>kern</c> lookup adds to <paramref name="first"/> and <paramref name="second"/>, in font units,
    /// when the two are next to each other and no lookup skips either: what KL-02's walk adds then. A pair is worked out
    /// once and kept, up to <see cref="PairCacheLimit"/> pairs, give or take one for each thread adding at the same time
    /// (P3.5 plan, Task 6a).
    /// </summary>
    public (int First, int Second) PairKerning(ushort first, ushort second)
    {
        var key = ((uint)first << 16) | second;
        if (_pairs.TryGetValue(key, out var kerning))
        {
            return kerning;
        }

        for (var l = 0; l < KerningLookups.Count; l++)
        {
            if (KerningLookups[l].TryGetAdjustment(first, second, out var firstAdvance, out var secondAdvance))
            {
                kerning = (kerning.First + firstAdvance, kerning.Second + secondAdvance);
            }
        }

        if (Volatile.Read(ref _cachedPairs) < PairCacheLimit && _pairs.TryAdd(key, kerning))
        {
            Interlocked.Increment(ref _cachedPairs);
        }

        return kerning;
    }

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
