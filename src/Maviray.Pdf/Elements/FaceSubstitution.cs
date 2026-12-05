using Maviray.Pdf.Fonts;

namespace Maviray.Pdf.Elements;

/// <summary>
/// A family of a span whose asked weight or slant it doesn't have, so <paramref name="Face"/> stands in: the family itself
/// at font index 0, or one of its fallbacks after it (L-14, TX-04). A fallback's is reported only when it draws a glyph.
/// </summary>
internal sealed record FaceSubstitution(string Family, int Weight, bool Italic, FontFace Face, int Span, int FontIndex);
