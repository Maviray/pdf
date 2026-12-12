namespace Maviray.Pdf.Text;

/// <summary>
/// The background of one span on one line (spec SP-02): x and width from the paragraph's left edge, as its
/// decorations' are, and its top, from the line's top, and height, from the span's ascent above the line's baseline to
/// its descent below it at its size, cut to the line.
/// </summary>
internal readonly record struct TextBackground(int SpanIndex, double X, double Width, double Top, double Height);
