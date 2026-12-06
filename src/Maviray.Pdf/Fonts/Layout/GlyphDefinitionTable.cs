namespace Maviray.Pdf.Fonts.Layout;

/// <summary>
/// The GDEF table's glyph classes, mark attachment classes and mark glyph sets, which the lookup flags need (spec OT-01).
/// Major version 1 is read; a minor version of 2 or more has mark glyph sets (P3.2 plan, ruling 11). The attachment
/// list, the caret list and version 1.3's item variation store aren't read, so their offsets aren't checked.
/// </summary>
internal sealed class GlyphDefinitionTable
{
    // Each glyph's class, which every lookup filter reads for every glyph it matches (P3.5 plan, Task 6a).
    private readonly ushort[] _glyphClasses;
    private readonly ClassDefinitionTable _attachmentClasses;
    private readonly CoverageTable[] _markSets;

    private GlyphDefinitionTable(ClassDefinitionTable glyphClasses, ClassDefinitionTable attachmentClasses, CoverageTable[] markSets)
    {
        _glyphClasses = glyphClasses.ToArray();
        _attachmentClasses = attachmentClasses;
        _markSets = markSets;
    }

    /// <summary>Reads the GDEF table's classes and mark glyph sets.</summary>
    /// <exception cref="InvalidDataException">The table is damaged.</exception>
    public static GlyphDefinitionTable Read(ReadOnlySpan<byte> gdef)
    {
        var table = new FontTableReader(gdef, "GDEF", ReadBudget.For(gdef.Length));
        var major = table.UInt16(0);
        var minor = table.UInt16(2);
        if (major != 1)
        {
            throw table.Error($"has version {major}.{minor}, which isn't 1.x");
        }

        var glyphClassOffset = table.UInt16(4);
        var attachmentClassOffset = table.UInt16(10);
        var markSetsOffset = minor >= 2 ? table.UInt16(12) : 0;
        if (minor >= 3)
        {
            _ = table.UInt32(14); // the item variation store's offset: part of the header, never followed
        }

        var glyphClasses = glyphClassOffset == 0 ? ClassDefinitionTable.Empty : ClassDefinitionTable.Read(table, glyphClassOffset);
        var attachmentClasses = attachmentClassOffset == 0 ? ClassDefinitionTable.Empty : ClassDefinitionTable.Read(table, attachmentClassOffset);
        return new GlyphDefinitionTable(glyphClasses, attachmentClasses, markSetsOffset == 0 ? [] : ReadMarkSets(table, markSetsOffset));
    }

    /// <summary>The glyph's class: 1 base, 2 ligature, 3 mark, 4 component, and 0 for none.</summary>
    public ushort GlyphClass(ushort glyph) => glyph < _glyphClasses.Length ? _glyphClasses[glyph] : (ushort)0;

    /// <summary>The mark's attachment class, or 0.</summary>
    public ushort MarkAttachmentClass(ushort glyph) => _attachmentClasses.ClassOf(glyph);

    /// <summary>Whether mark glyph set <paramref name="set"/> holds the glyph; a set the table doesn't have holds none.</summary>
    public bool IsInMarkSet(ushort set, ushort glyph) => set < _markSets.Length && _markSets[set].IndexOf(glyph) >= 0;

    private static CoverageTable[] ReadMarkSets(FontTableReader table, int offset)
    {
        var format = table.UInt16(offset);
        if (format != 1)
        {
            throw table.Error($"has mark glyph sets of format {format}, which isn't 1");
        }

        var count = table.UInt16(offset + 2);
        table.Spend(count);
        var sets = new CoverageTable[count];
        var setsRead = new Dictionary<uint, CoverageTable>();
        for (var i = 0; i < count; i++)
        {
            var setOffset = table.UInt32(offset + 4 + (4 * i));
            if (setOffset > (uint)(table.Length - offset))
            {
                throw table.Error($"places mark glyph set {i} at {setOffset} from its list, outside its {table.Length} bytes");
            }

            // A coverage that several sets share is read once.
            if (!setsRead.TryGetValue(setOffset, out var set))
            {
                setsRead[setOffset] = set = CoverageTable.Read(table, offset + (int)setOffset);
            }

            sets[i] = set;
        }

        return sets;
    }
}
