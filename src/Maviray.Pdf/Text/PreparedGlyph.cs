using System.Runtime.InteropServices;

namespace Maviray.Pdf.Text;

/// <summary>
/// A glyph that preparation resolved for a code point (spec T-07): its glyph ID, the code point it copies out as, and
/// its advance in points at the span's size. A ligature's glyph sits on its first letter's code point, and copies out as
/// its text instead (KL-02). The layout is automatic, so <see cref="Ligature"/> fits in the padding, and the record stays
/// 16 bytes (P3.4 plan, ruling 4).
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct PreparedGlyph(ushort GlyphId, int CodePoint, double Advance)
{
    /// <summary>0 for a glyph that isn't a ligature; for a ligature, the 1-based index of its text in its paragraph
    /// (<see cref="PreparedParagraph.LigatureText(ushort)"/>).</summary>
    public ushort Ligature { get; init; }
}
