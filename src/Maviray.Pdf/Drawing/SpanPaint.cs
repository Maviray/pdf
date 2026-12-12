using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Drawing;

/// <summary>
/// The colours a span is drawn in (spec SP-02, SP-03; P3.13 plan, ruling 7): its text's, its underline's, its
/// strikethrough's and its background's. A line without a colour of its own has the text's, and a span without a
/// background has none.
/// </summary>
internal readonly record struct SpanPaint(RgbColor Text, RgbColor Underline, RgbColor Strikethrough, RgbColor? Background = null)
{
    /// <summary>A span's paint with both lines in its text's colour, and no background.</summary>
    public SpanPaint(RgbColor text)
        : this(text, text, text)
    {
    }
}
