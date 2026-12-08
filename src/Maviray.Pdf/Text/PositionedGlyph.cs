using System.Runtime.InteropServices;

namespace Maviray.Pdf.Text;

/// <summary>
/// A glyph placed on a line (spec T-14): its glyph ID, the code point it copies out as, its x position from the
/// paragraph's left edge, and the extra advance after it, which is the letter spacing after its cluster. A ligature copies
/// out as its text instead (KL-02). The layout is automatic, so <see cref="Ligature"/> fits in the padding, and the record
/// stays 24 bytes (P3.4 plan, ruling 4).
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct PositionedGlyph(ushort GlyphId, int CodePoint, double X, double ExtraAdvance)
{
    /// <summary>0 for a glyph that isn't a ligature; for a ligature, the 1-based index of its text in its paragraph
    /// (<see cref="PreparedParagraph.LigatureText(ushort)"/>).</summary>
    public ushort Ligature { get; init; }
}
