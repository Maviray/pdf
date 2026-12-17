namespace Maviray.Pdf.Fonts.Cff;

/// <summary>
/// A CID-keyed font's FDSelect: each glyph's Font DICT, in format 0 or 3 (spec CF-01; P3.24 plan, ruling 8). Format 3's
/// ranges start at glyph 0, rise, stay below the glyph count, and end at a sentinel equal to it; every Font DICT given
/// is in the FDArray.
/// </summary>
internal sealed class CffFdSelect
{
    private readonly byte[] _fontDicts;

    private CffFdSelect(byte[] fontDicts) => _fontDicts = fontDicts;

    /// <summary>Reads the FDSelect at <paramref name="offset"/>, spending its ranges, or its glyphs in format 0.</summary>
    /// <exception cref="InvalidDataException">The FDSelect is damaged.</exception>
    public static CffFdSelect Read(FontTableReader table, int offset, int glyphCount, int fontDictCount)
    {
        var fontDicts = new byte[glyphCount];
        var format = table.Slice(offset, 1)[0];
        switch (format)
        {
            case 0:
                table.Spend(glyphCount);
                table.Slice(offset + 1, glyphCount).CopyTo(fontDicts);
                for (var g = 0; g < glyphCount; g++)
                {
                    Check(table, g, fontDicts[g], fontDictCount);
                }

                break;
            case 3:
                var ranges = table.UInt16(offset + 1);
                if (ranges == 0)
                {
                    throw table.Error("has an FDSelect with no ranges");
                }

                table.Spend(ranges);
                var previous = -1;
                for (var i = 0; i < ranges; i++)
                {
                    var record = offset + 3 + (3 * i);
                    var first = table.UInt16(record);
                    var fontDict = table.Slice(record + 2, 1)[0];
                    if (i == 0 && first != 0)
                    {
                        throw table.Error($"has an FDSelect whose first range starts at glyph {first}, not 0");
                    }

                    if (i > 0 && first <= previous)
                    {
                        throw table.Error($"has an FDSelect whose range {i + 1} starts at glyph {first}, not after the one before");
                    }

                    if (first >= glyphCount)
                    {
                        throw table.Error($"has an FDSelect whose range {i + 1} starts at glyph {first}, past its last glyph");
                    }

                    Check(table, first, fontDict, fontDictCount);
                    fontDicts.AsSpan(first).Fill(fontDict);
                    previous = first;
                }

                var sentinel = table.UInt16(offset + 3 + (3 * ranges));
                if (sentinel != glyphCount)
                {
                    throw table.Error($"has an FDSelect whose sentinel is {sentinel}, not the glyph count {glyphCount}");
                }

                break;
            default:
                throw table.Error($"has an FDSelect in format {format}, not 0 or 3");
        }

        return new CffFdSelect(fontDicts);
    }

    /// <summary>The index of the glyph's Font DICT in the FDArray.</summary>
    public int FontDictOf(ushort glyph) => _fontDicts[glyph];

    private static void Check(FontTableReader table, int glyph, int fontDict, int fontDictCount)
    {
        if (fontDict >= fontDictCount)
        {
            throw table.Error($"has an FDSelect that gives glyph {glyph} Font DICT {fontDict}, and the FDArray has {fontDictCount}");
        }
    }
}
