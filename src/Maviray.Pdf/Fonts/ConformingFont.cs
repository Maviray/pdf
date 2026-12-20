namespace Maviray.Pdf.Fonts;

/// <summary>
/// What PDF/A needs of a font that is embedded (spec E-04). Outside PDF/A a damaged glyph is the font's own problem, and
/// a font that may not be subset goes in as it is (F-11). In PDF/A a glyph that can't be drawn is a character lost from
/// the archive, and a validator that can't read the font rejects the file. A font with CFF outlines passes at once:
/// building its program checks every glyph the program holds, in every document, and the program carries none of the
/// tables a whole TrueType font does (P3.25 plan, ruling 12).
/// </summary>
internal static class ConformingFont
{
    private const uint PostWithNames = 0x00020000;
    private const int PostHeaderLength = 32;
    private const int StandardNames = 258;

    /// <summary>Checks the glyphs that are used, with their components, and the tables of a font that is embedded whole.</summary>
    /// <param name="font">The font.</param>
    /// <param name="glyphs">The original glyph of each CID, from CID 0.</param>
    /// <exception cref="InvalidDataException">The font is damaged. The message names it.</exception>
    public static void Check(TrueTypeFont font, IReadOnlyList<ushort> glyphs)
    {
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(glyphs);
        if (font.Outlines == FontOutlines.Cff)
        {
            return;
        }

        try
        {
            foreach (var glyph in GlyphClosure.Resolve(font, glyphs))
            {
                SimpleGlyph.Check(font.GetGlyphData(glyph), glyph);
            }

            if (font.Embedding == FontEmbedding.Whole)
            {
                CheckPost(font);
                CheckCharacterMap(font);
            }
        }
        catch (InvalidDataException error)
        {
            var name = font.PostScriptName ?? font.FamilyName ?? "The font";
            throw new InvalidDataException($"{name}: {error.Message} PDF/A needs an undamaged font.", error);
        }
    }

    // Version 2.0 names every glyph: the number of glyphs, an index for each, and the names past the standard ones.
    private static void CheckPost(TrueTypeFont font)
    {
        if (!font.TryGetTable("post", out var table))
        {
            return;
        }

        var reader = new FontTableReader(table, "post");
        if (reader.UInt32(0) != PostWithNames)
        {
            return;
        }

        var glyphs = reader.UInt16(PostHeaderLength);
        var names = 0;
        for (var glyph = 0; glyph < glyphs; glyph++)
        {
            names = Math.Max(names, reader.UInt16(PostHeaderLength + 2 + (2 * glyph)) + 1 - StandardNames);
        }

        var position = PostHeaderLength + 2 + (2 * glyphs);
        for (var name = 0; name < names; name++)
        {
            position += 1 + reader.Slice(position, 1)[0];
        }

        _ = reader.Slice(0, position);
    }

    // The subtable the characters come from is checked when the font loads. A record of another one must at least point
    // into the table.
    private static void CheckCharacterMap(TrueTypeFont font)
    {
        _ = font.TryGetTable("cmap", out var table);
        var reader = new FontTableReader(table, "cmap");
        var records = reader.UInt16(2);
        for (var i = 0; i < records; i++)
        {
            var offset = reader.UInt32(4 + (8 * i) + 4);
            if (offset > reader.Length - 2)
            {
                throw reader.Error($"has a subtable at {offset}, and is {reader.Length} bytes long");
            }
        }
    }
}
