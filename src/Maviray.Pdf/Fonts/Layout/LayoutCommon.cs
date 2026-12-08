using System.Text;

namespace Maviray.Pdf.Fonts.Layout;

/// <summary>
/// What GSUB and GPOS share (spec OT-01 and OT-02; P3.2 plan, rulings 3 and 6): the header, the script and feature lists
/// that select a feature's lookups, and the lookup list with its extensions.
/// </summary>
internal static class LayoutCommon
{
    private const ushort UseMarkFilteringSet = 0x0010;
    private const ushort NoRequiredFeature = 0xFFFF;

    // The scripts whose default language systems are read: the library doesn't detect scripts, and a lookup of one of
    // these touches only its own glyphs, so one list serves a span in any of them.
    private static readonly uint[] Scripts = [Tag("DFLT"), Tag("latn"), Tag("cyrl"), Tag("grek")];

    /// <summary>
    /// The lookups of <paramref name="featureTag"/> in the default language systems of <c>DFLT</c>, <c>latn</c>,
    /// <c>cyrl</c> and <c>grek</c>, with their required features: each once, in the lookup list's order.
    /// <paramref name="hasFeature"/> says whether any of those systems names the feature, whatever its lookups.
    /// </summary>
    /// <exception cref="InvalidDataException">The table is damaged.</exception>
    public static int[] SelectLookups(FontTableReader table, string featureTag, out bool hasFeature)
    {
        var (scriptList, featureList, lookupList) = ReadHeader(table);
        var featureCount = table.UInt16(featureList);
        var lookupCount = table.UInt16(lookupList);
        var wanted = Tag(featureTag);
        var featureRead = new bool[featureCount];
        var systemsRead = new HashSet<int>();
        var lookupSelected = new bool[lookupCount];
        hasFeature = false;

        var scriptCount = table.UInt16(scriptList);
        for (var s = 0; s < scriptCount; s++)
        {
            var record = scriptList + 2 + (6 * s);
            var scriptTag = table.UInt32(record);
            if (!Scripts.Contains(scriptTag))
            {
                continue;
            }

            var script = scriptList + table.UInt16(record + 4);
            var defaultSystem = table.UInt16(script);
            if (defaultSystem == 0)
            {
                continue;
            }

            // Each language system is read once, however many script records point to it.
            var system = script + defaultSystem;
            if (!systemsRead.Add(system))
            {
                continue;
            }

            var required = table.UInt16(system + 2);
            var count = table.UInt16(system + 4);
            table.Spend(count);
            for (var f = -1; f < count; f++)
            {
                var featureIndex = f < 0 ? required : table.UInt16(system + 6 + (2 * f));
                if (f < 0 && required == NoRequiredFeature)
                {
                    continue;
                }

                if (featureIndex >= featureCount)
                {
                    throw table.Error($"names feature {featureIndex} in the '{Name(scriptTag)}' script, past its {featureCount} features");
                }

                // Each feature is read once, however often it is named, so the work stays within the table's size.
                if (featureRead[featureIndex])
                {
                    continue;
                }

                featureRead[featureIndex] = true;
                var featureRecord = featureList + 2 + (6 * featureIndex);
                if (table.UInt32(featureRecord) != wanted)
                {
                    continue;
                }

                hasFeature = true;
                var feature = featureList + table.UInt16(featureRecord + 4);
                var lookups = table.UInt16(feature + 2);
                for (var l = 0; l < lookups; l++)
                {
                    var lookupIndex = table.UInt16(feature + 4 + (2 * l));
                    if (lookupIndex >= lookupCount)
                    {
                        throw table.Error($"names lookup {lookupIndex} in its '{featureTag}' feature, past its {lookupCount} lookups");
                    }

                    lookupSelected[lookupIndex] = true;
                }
            }
        }

        return [.. Enumerable.Range(0, lookupCount).Where(i => lookupSelected[i])];
    }

    /// <summary>
    /// The lookup at <paramref name="lookupIndex"/>, with an extension (<paramref name="extensionType"/>: 7 in GSUB, 9 in
    /// GPOS) resolved to the subtable behind it.
    /// </summary>
    /// <exception cref="InvalidDataException">The lookup is damaged.</exception>
    public static LayoutLookup ReadLookup(FontTableReader table, int lookupIndex, ushort extensionType)
    {
        var (_, _, lookupList) = ReadHeader(table);
        var lookupCount = table.UInt16(lookupList);
        if (lookupIndex >= lookupCount)
        {
            throw table.Error($"has no lookup {lookupIndex}: it has {lookupCount}");
        }

        var lookup = lookupList + table.UInt16(lookupList + 2 + (2 * lookupIndex));
        var type = table.UInt16(lookup);
        var flags = table.UInt16(lookup + 2);
        var count = table.UInt16(lookup + 4);
        table.Spend(count + ReadBudget.Structure);
        var offsets = new int[count];
        for (var i = 0; i < count; i++)
        {
            offsets[i] = lookup + table.UInt16(lookup + 6 + (2 * i));
        }

        // A subtable named again can't apply where it didn't the first time, so each is kept once.
        offsets = WithoutRepeats(offsets);

        var markFilteringSet = (flags & UseMarkFilteringSet) != 0 ? table.UInt16(lookup + 6 + (2 * count)) : (ushort)0;
        if (type != extensionType)
        {
            return new LayoutLookup(lookupIndex, type, flags, markFilteringSet, offsets);
        }

        ushort realType = extensionType;
        for (var i = 0; i < offsets.Length; i++)
        {
            var extension = offsets[i];
            var format = table.UInt16(extension);
            if (format != 1)
            {
                throw table.Error($"has an extension subtable of format {format} in lookup {lookupIndex}, which isn't 1");
            }

            var innerType = table.UInt16(extension + 2);
            if (innerType == extensionType)
            {
                throw table.Error($"has an extension subtable in lookup {lookupIndex} that points to another extension");
            }

            if (i > 0 && innerType != realType)
            {
                throw table.Error($"has extension subtables of types {realType} and {innerType} in lookup {lookupIndex}");
            }

            realType = innerType;
            var inner = table.UInt32(extension + 4);
            if (inner > (uint)(table.Length - extension))
            {
                throw table.Error($"places an extension subtable of lookup {lookupIndex} at {inner} from its start, outside its {table.Length} bytes");
            }

            offsets[i] = extension + (int)inner;
        }

        return new LayoutLookup(lookupIndex, realType, flags, markFilteringSet, WithoutRepeats(offsets));
    }

    // The offsets in their order, each once. Most lookups have a few subtables, so a set is made only for many.
    private static int[] WithoutRepeats(int[] offsets)
    {
        if (offsets.Length < 2)
        {
            return offsets;
        }

        var seen = offsets.Length > 16 ? new HashSet<int>() : null;
        var kept = new List<int>(Math.Min(offsets.Length, 16));
        foreach (var offset in offsets)
        {
            if (seen is null ? !kept.Contains(offset) : seen.Add(offset))
            {
                kept.Add(offset);
            }
        }

        return kept.Count == offsets.Length ? offsets : [.. kept];
    }

    // The offsets of the script, feature and lookup lists. Version 1.1's feature variations aren't followed.
    private static (int ScriptList, int FeatureList, int LookupList) ReadHeader(FontTableReader table)
    {
        var major = table.UInt16(0);
        var minor = table.UInt16(2);
        if (major != 1)
        {
            throw table.Error($"has version {major}.{minor}, which isn't 1.x");
        }

        return (table.UInt16(4), table.UInt16(6), table.UInt16(8));
    }

    private static uint Tag(string tag) =>
        (uint)((tag[0] << 24) | (tag[1] << 16) | (tag[2] << 8) | tag[3]);

    private static string Name(uint tag) =>
        Encoding.Latin1.GetString([(byte)(tag >> 24), (byte)(tag >> 16), (byte)(tag >> 8), (byte)tag]);
}
