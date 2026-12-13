namespace Maviray.Pdf.Text;

/// <summary>
/// An underline or strikethrough of one span on one line, as a filled rectangle (spec T-11): x and width from the
/// paragraph's left edge, and its top edge measured down from the line's top, with the stroke extending downward from
/// it by its thickness. A line of another style is drawn from that rectangle (SP-03; P3.13 plan, ruling 6).
/// </summary>
internal readonly record struct TextDecoration(
    DecorationKind Kind,
    int SpanIndex,
    double X,
    double Width,
    double Top,
    double Thickness,
    TextLineStyle Style = TextLineStyle.Solid);
