namespace Maviray.Pdf.Text;

/// <summary>
/// A paragraph's glyphs after its ligatures formed (spec KL-02; P3.4 plan, ruling 3).
/// </summary>
/// <param name="GlyphStarts">Where each code point's glyphs start, with the glyph count at the end. A code point that
/// continues a ligature has none.</param>
/// <param name="Glyphs">The glyphs, each ligature in place of its first letter's glyph.</param>
/// <param name="Continues">Per code point: whether its cluster continues a ligature, drawing nothing.</param>
/// <param name="Texts">Each ligature's text: <c>Texts[n - 1]</c> is the text of <see cref="PreparedGlyph.Ligature"/>
/// <c>n</c>.</param>
internal sealed record LigatedGlyphs(int[] GlyphStarts, PreparedGlyph[] Glyphs, bool[] Continues, string[] Texts);
