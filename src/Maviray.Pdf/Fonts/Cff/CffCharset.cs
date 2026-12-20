namespace Maviray.Pdf.Fonts.Cff;

/// <summary>
/// A name-keyed font's charset: each glyph's SID, which seac's components are found by (spec CF-02; P3.24 plan,
/// ruling 7). Formats 0, 1 and 2 are read, and offset 0 is the predefined ISOAdobe charset, the identity up to 228.
/// The Expert and ExpertSubset charsets, offsets 1 and 2, aren't read: they find no glyph, and give every glyph SID 0.
/// </summary>
internal sealed class CffCharset
{
    private const int IsoAdobeGlyphs = 229;

    private readonly ushort[]? _sids;

    private CffCharset(ushort[]? sids) => _sids = sids;

    /// <summary>Reads the charset the Top DICT's <paramref name="offset"/> gives, spending the glyph count.</summary>
    /// <exception cref="InvalidDataException">The charset is damaged.</exception>
    public static CffCharset Read(FontTableReader table, int offset, int glyphCount)
    {
        switch (offset)
        {
            case 0:
                if (glyphCount > IsoAdobeGlyphs)
                {
                    throw table.Error($"has the predefined ISOAdobe charset and {glyphCount} glyphs, more than its {IsoAdobeGlyphs}");
                }

                return new CffCharset([.. Enumerable.Range(0, glyphCount).Select(g => (ushort)g)]);
            case 1 or 2:
                return new CffCharset(null);
        }

        table.Spend(glyphCount);
        var sids = new ushort[glyphCount];
        var format = table.Slice(offset, 1)[0];
        var at = offset + 1;
        switch (format)
        {
            case 0:
                for (var g = 1; g < glyphCount; g++)
                {
                    sids[g] = table.UInt16(at + (2 * (g - 1)));
                }

                break;
            case 1 or 2:
                for (var g = 1; g < glyphCount;)
                {
                    var first = table.UInt16(at);
                    var left = format == 1 ? table.Slice(at + 2, 1)[0] : table.UInt16(at + 2);
                    at += format == 1 ? 3 : 4;
                    if (first + left > ushort.MaxValue)
                    {
                        throw table.Error($"has a charset range from SID {first} that runs past SID {ushort.MaxValue}");
                    }

                    for (var k = 0; k <= left && g < glyphCount; k++)
                    {
                        sids[g++] = (ushort)(first + k);
                    }
                }

                break;
            default:
                throw table.Error($"has a charset in format {format}, not 0 to 2");
        }

        return new CffCharset(sids);
    }

    /// <summary>The glyph's SID; 0 in a charset that isn't read.</summary>
    public ushort SidOf(ushort glyph) => _sids is null ? (ushort)0 : _sids[glyph];

    /// <summary>The first glyph whose SID is <paramref name="sid"/>.</summary>
    public bool TryGetGlyph(ushort sid, out ushort glyph)
    {
        glyph = 0;
        if (_sids is null)
        {
            return false;
        }

        var index = Array.IndexOf(_sids, sid);
        if (index < 0)
        {
            return false;
        }

        glyph = (ushort)index;
        return true;
    }
}
