namespace Maviray.Pdf.Text;

/// <summary>
/// The glyphs of one span on one line, in order (spec T-14). <see cref="X"/> is its first glyph's position from the
/// paragraph's left edge; the drawing side looks up the span's font, size and colour by <see cref="SpanIndex"/>. An
/// element's box is a run of its <see cref="InlineSpan"/> with no glyphs, whose <see cref="X"/> is the box's left edge
/// (IE-01; P3.15 plan, ruling 1).
/// </summary>
internal sealed class GlyphRun(int spanIndex, double x, IReadOnlyList<PositionedGlyph> glyphs, int fontIndex = 0)
{
    public int SpanIndex { get; } = spanIndex;

    public double X { get; } = x;

    public IReadOnlyList<PositionedGlyph> Glyphs { get; } = glyphs;

    /// <summary>The index of its font in the span's <see cref="SpanStyle.Fonts"/>: 0 for the span's own font (TX-04).</summary>
    public int FontIndex { get; } = fontIndex;
}
