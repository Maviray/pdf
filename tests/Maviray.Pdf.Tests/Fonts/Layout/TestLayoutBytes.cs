using System.Buffers.Binary;

namespace Maviray.Pdf.Tests.Fonts.Layout;

/// <summary>
/// Big-endian writers for the parts of OpenType's layout tables, so each test builds exactly the bytes it reads. Each
/// writer gives a part on its own; a part that points to others lays them out after itself, with offsets from its start.
/// </summary>
internal static class TestLayoutBytes
{
    /// <summary>A format-1 coverage that lists <paramref name="glyphs"/> in the order given.</summary>
    public static byte[] Coverage(params ushort[] glyphs) => Words([1, (ushort)glyphs.Length, .. glyphs]);

    /// <summary>A format-2 coverage of <paramref name="ranges"/>, each with the start index given.</summary>
    public static byte[] CoverageRanges(params (ushort Start, ushort End, ushort StartIndex)[] ranges) =>
        Words([2, (ushort)ranges.Length, .. ranges.SelectMany(r => new[] { r.Start, r.End, r.StartIndex })]);

    /// <summary>A format-1 class definition: <paramref name="classes"/> for the glyphs from <paramref name="startGlyph"/>.</summary>
    public static byte[] ClassDefinition(ushort startGlyph, params ushort[] classes) =>
        Words([1, startGlyph, (ushort)classes.Length, .. classes]);

    /// <summary>A format-2 class definition of <paramref name="ranges"/>.</summary>
    public static byte[] ClassRanges(params (ushort Start, ushort End, ushort Class)[] ranges) =>
        Words([2, (ushort)ranges.Length, .. ranges.SelectMany(r => new[] { r.Start, r.End, r.Class })]);

    /// <summary>
    /// A format-1 pair adjustment: <paramref name="coverage"/>, as given, and a pair set for each entry of
    /// <paramref name="sets"/>, each record with one value for each field its value format sets.
    /// </summary>
    public static byte[] PairSets(ushort valueFormat1, ushort valueFormat2, ushort[] coverage, params (ushort Second, short[] Value1, short[] Value2)[][] sets)
    {
        var setBytes = sets.Select(set => Words([(ushort)set.Length, .. set.SelectMany(r => new[] { r.Second }.Concat(Values(r.Value1)).Concat(Values(r.Value2)))])).ToList();
        var headerLength = 10 + (2 * sets.Length);
        var coverageBytes = Coverage(coverage);
        var position = headerLength + coverageBytes.Length;
        var offsets = new List<ushort>();
        foreach (var set in setBytes)
        {
            offsets.Add((ushort)position);
            position += set.Length;
        }

        return [.. Words([1, (ushort)headerLength, valueFormat1, valueFormat2, (ushort)sets.Length, .. offsets]), .. coverageBytes, .. setBytes.SelectMany(s => s)];
    }

    /// <summary>Format-1 pairs that adjust the first glyph's advance only (value formats 4 and 0), grouped by first glyph.</summary>
    public static byte[] KernPairs(params (ushort First, ushort Second, short Advance)[] pairs)
    {
        var groups = pairs.GroupBy(p => p.First).OrderBy(g => g.Key).ToList();
        return PairSets(4, 0, [.. groups.Select(g => g.Key)], [.. groups.Select(g => g.Select(p => (p.Second, new[] { p.Advance }, Array.Empty<short>())).ToArray())]);
    }

    /// <summary>A format-1 pair adjustment whose first glyphs all share one pair set, at one offset.</summary>
    public static byte[] KernPairsSharingOneSet(ushort[] firstGlyphs, params (ushort Second, short Advance)[] set)
    {
        var headerLength = 10 + (2 * firstGlyphs.Length);
        var coverageBytes = Coverage(firstGlyphs);
        var setOffset = (ushort)(headerLength + coverageBytes.Length);
        return
        [
            .. Words([1, (ushort)headerLength, 4, 0, (ushort)firstGlyphs.Length, .. Enumerable.Repeat(setOffset, firstGlyphs.Length)]),
            .. coverageBytes,
            .. Words([(ushort)set.Length, .. set.SelectMany(r => new[] { r.Second, (ushort)r.Advance })]),
        ];
    }

    /// <summary>
    /// A format-2 pair adjustment: its header, its records, each from <paramref name="values"/> by its two classes,
    /// then its coverage and class definitions.
    /// </summary>
    public static byte[] ClassPairs(
        ushort valueFormat1,
        ushort valueFormat2,
        ushort[] coverage,
        byte[] classDefinition1,
        byte[] classDefinition2,
        ushort class1Count,
        ushort class2Count,
        Func<int, int, (short[] Value1, short[] Value2)> values)
    {
        var coverageBytes = Coverage(coverage);
        var records = new List<byte>();
        for (var c1 = 0; c1 < class1Count && (valueFormat1 | valueFormat2) != 0; c1++)
        {
            for (var c2 = 0; c2 < class2Count; c2++)
            {
                var (value1, value2) = values(c1, c2);
                records.AddRange(Words([.. Values(value1), .. Values(value2)]));
            }
        }

        // The records follow the header, as OpenType places them; the coverage and class definitions come after.
        var coverageOffset = 16 + records.Count;
        var classDefinition1Offset = coverageOffset + coverageBytes.Length;
        var classDefinition2Offset = classDefinition1Offset + classDefinition1.Length;
        return
        [
            .. Words(2, (ushort)coverageOffset, valueFormat1, valueFormat2, (ushort)classDefinition1Offset, (ushort)classDefinition2Offset, class1Count, class2Count),
            .. records,
            .. coverageBytes,
            .. classDefinition1,
            .. classDefinition2,
        ];
    }

    /// <summary>Format-2 pairs that adjust the first glyph's advance only: <paramref name="advances"/>[class1, class2].</summary>
    public static byte[] KernClasses(ushort[] coverage, byte[] classDefinition1, byte[] classDefinition2, short[,] advances) =>
        ClassPairs(4, 0, coverage, classDefinition1, classDefinition2, (ushort)advances.GetLength(0), (ushort)advances.GetLength(1), (c1, c2) => ([advances[c1, c2]], []));

    /// <summary>
    /// A ligature substitution: <paramref name="coverage"/>, as given, and a ligature set for each entry of
    /// <paramref name="sets"/>, its ligatures in the order given. A ligature's component count is its components'
    /// length, the first among them.
    /// </summary>
    public static byte[] LigatureSets(ushort[] coverage, params (ushort[] Components, ushort Ligature)[][] sets)
    {
        var setBytes = sets.Select(set =>
        {
            var ligatures = set.Select(l => Words([l.Ligature, (ushort)l.Components.Length, .. l.Components.Skip(1)])).ToList();
            var position = 2 + (2 * ligatures.Count);
            var offsets = new List<ushort>();
            foreach (var ligature in ligatures)
            {
                offsets.Add((ushort)position);
                position += ligature.Length;
            }

            return (byte[])[.. Words([(ushort)ligatures.Count, .. offsets]), .. ligatures.SelectMany(l => l)];
        }).ToList();
        var headerLength = 6 + (2 * sets.Length);
        var coverageBytes = Coverage(coverage);
        var setPosition = headerLength + coverageBytes.Length;
        var setOffsets = new List<ushort>();
        foreach (var set in setBytes)
        {
            setOffsets.Add((ushort)setPosition);
            setPosition += set.Length;
        }

        return [.. Words([1, (ushort)headerLength, (ushort)sets.Length, .. setOffsets]), .. coverageBytes, .. setBytes.SelectMany(s => s)];
    }

    /// <summary>A ligature substitution of <paramref name="ligatures"/>, grouped by first glyph, each group in the order given.</summary>
    public static byte[] Ligatures(params (ushort[] Components, ushort Ligature)[] ligatures)
    {
        var groups = ligatures.GroupBy(l => l.Components[0]).OrderBy(g => g.Key).ToList();
        return LigatureSets([.. groups.Select(g => g.Key)], [.. groups.Select(g => g.ToArray())]);
    }

    /// <summary>An extension subtable (GSUB type 7, GPOS type 9) of <paramref name="type"/>, with the subtable after it.</summary>
    public static byte[] Extension(ushort type, byte[] subtable) => [.. Words(1, type, 0, 8), .. subtable];

    private static IEnumerable<ushort> Values(short[] values) => values.Select(v => (ushort)v);

    /// <summary>Each value as a big-endian uint16.</summary>
    public static byte[] Words(params ushort[] values)
    {
        var bytes = new byte[2 * values.Length];
        for (var i = 0; i < values.Length; i++)
        {
            BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(2 * i), values[i]);
        }

        return bytes;
    }
}
