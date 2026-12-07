namespace Maviray.Pdf.Text;

/// <summary>
/// The part of a line a linked span covers (spec LK-02; P3.6 plan, ruling 7): x and width from the paragraph's left
/// edge, measured as the span's underline is. It runs from the line's top to its bottom.
/// </summary>
/// <param name="SpanIndex">The span's index in its paragraph.</param>
/// <param name="X">Where the area starts, from the paragraph's left edge.</param>
/// <param name="Width">The area's width.</param>
internal readonly record struct LinkArea(int SpanIndex, double X, double Width);
