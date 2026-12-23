using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Drawing;

/// <summary>
/// The colours a span is drawn in (spec SP-02, SP-03; P3.13 plan, ruling 7): its text's, its underline's, its
/// strikethrough's and its background's. A line without a colour of its own has the text's, and a span without a
/// background has none.
/// </summary>
/// <remarks>
/// A paint holds its text's colour, and the others only where one differs or the span has a background, so a
/// paragraph whose spans use neither keeps a colour a span, as it did before SP-02 and SP-03 (#153's review).
/// </remarks>
internal readonly record struct SpanPaint
{
    private readonly Accents? _accents;

    public SpanPaint(DeviceColor text, DeviceColor underline, DeviceColor strikethrough, DeviceColor? background = null)
    {
        Text = text;
        _accents = underline == text && strikethrough == text && background is null
            ? null
            : new Accents(underline, strikethrough, background);
    }

    /// <summary>A span's paint with both lines in its text's colour, and no background.</summary>
    public SpanPaint(DeviceColor text)
        : this(text, text, text)
    {
    }

    public DeviceColor Text { get; }

    public DeviceColor Underline => _accents?.Underline ?? Text;

    public DeviceColor Strikethrough => _accents?.Strikethrough ?? Text;

    public DeviceColor? Background => _accents?.Background;

    // The colours that differ from the text's, compared by value, so two paints of the same colours are equal.
    private sealed record Accents(DeviceColor Underline, DeviceColor Strikethrough, DeviceColor? Background);
}
