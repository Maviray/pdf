namespace Maviray.Pdf.Text;

/// <summary>
/// A list of spans, an alignment and how its paragraphs are set (spec T-14, PA-01). It keeps its own copy of the spans,
/// so it is immutable.
/// </summary>
internal sealed class Paragraph
{
    public Paragraph(IEnumerable<TextSpan> spans, TextAlignment alignment = TextAlignment.Left, ParagraphFormat? format = null)
    {
        ArgumentNullException.ThrowIfNull(spans);
        if (!Enum.IsDefined(alignment))
        {
            throw new ArgumentOutOfRangeException(nameof(alignment), alignment, "The alignment must be Left, Center, Right or Justify.");
        }

        var copy = spans.ToArray();
        for (var i = 0; i < copy.Length; i++)
        {
            if (copy[i] is null)
            {
                throw new ArgumentException($"Span {i} is null.", nameof(spans));
            }
        }

        Spans = copy;
        Alignment = alignment;
        Format = format;
    }

    public IReadOnlyList<TextSpan> Spans { get; }

    public TextAlignment Alignment { get; }

    /// <summary>The spacing, indent and line limit of its paragraphs, or null when it sets none (P3.14 plan, ruling 1).</summary>
    public ParagraphFormat? Format { get; }
}
