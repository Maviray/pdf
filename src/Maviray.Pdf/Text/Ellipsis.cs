namespace Maviray.Pdf.Text;

/// <summary>
/// The ellipsis a text cut by its line limit ends in (spec PA-02; P3.14 plan, ruling 5): U+2026 from the first of its
/// span's fonts that has it, else three full stops from the first that has one, letter-spaced as the span is, the last
/// without. Its glyphs are at the span's glyph size, so a raised or lowered span's ellipsis is as small as its text.
/// </summary>
internal sealed class Ellipsis
{
    private const int HorizontalEllipsis = 0x2026;
    private const int FullStop = 0x002E;

    private Ellipsis(int span, int font, PreparedGlyph[] glyphs, double spacing)
    {
        Span = span;
        Font = font;
        Glyphs = glyphs;
        Spacing = spacing;
        var width = spacing * (glyphs.Length - 1);
        foreach (var glyph in glyphs)
        {
            width += glyph.Advance;
        }

        Width = width;
    }

    /// <summary>The span it is drawn in.</summary>
    public int Span { get; }

    /// <summary>The index of the span's font its glyphs come from.</summary>
    public int Font { get; }

    public IReadOnlyList<PreparedGlyph> Glyphs { get; }

    /// <summary>The letter spacing after each glyph but the last.</summary>
    public double Spacing { get; }

    /// <summary>Its advances and the spacing between them.</summary>
    public double Width { get; }

    /// <summary>The ellipsis of span <paramref name="span"/>, or null when none of its fonts has U+2026 or a full stop.</summary>
    public static Ellipsis? Find(SpanStyle style, int span)
    {
        ArgumentNullException.ThrowIfNull(style);
        var fonts = style.Fonts;
        for (var f = 0; f < fonts.Count; f++)
        {
            var glyph = fonts[f].GetGlyphId(HorizontalEllipsis);
            if (glyph != 0)
            {
                return new Ellipsis(span, f, [PreparedParagraph.Glyph(fonts[f], style.GlyphSize, glyph, HorizontalEllipsis)], 0);
            }
        }

        for (var f = 0; f < fonts.Count; f++)
        {
            var glyph = fonts[f].GetGlyphId(FullStop);
            if (glyph != 0)
            {
                var stop = PreparedParagraph.Glyph(fonts[f], style.GlyphSize, glyph, FullStop);
                return new Ellipsis(span, f, [stop, stop, stop], style.LetterSpacing);
            }
        }

        return null;
    }
}
