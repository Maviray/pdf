using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Text;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>
/// A text call: its spans, each with its builder's style, and the alignment. It builds the Text element once the
/// compose callback is done, so a span styled after <c>.Text</c> returns is styled; after that, the span builders refuse
/// further calls.
/// </summary>
internal sealed class TextNode : Node
{
    private readonly List<TextSpanBuilder> _spans = [];
    private bool _built;

    public TextAlignment Alignment { get; set; } = TextAlignment.Left;

    /// <summary>The fewest lines left at the foot of a page when the paragraph splits there (TX-03).</summary>
    public int Orphans { get; set; } = 2;

    /// <summary>The fewest lines carried to the head of the next page (TX-03).</summary>
    public int Widows { get; set; } = 2;

    /// <summary>The space in points below each paragraph but the last (PA-01).</summary>
    public double ParagraphSpacing { get; set; }

    /// <summary>How far in points each paragraph's first line starts to the right (PA-01).</summary>
    public double FirstLineIndent { get; set; }

    /// <summary>The most lines the text draws, or null for no limit (PA-02).</summary>
    public int? MaxLines { get; set; }

    public TextSpanBuilder Add(TextRunKind kind, string text)
    {
        ThrowIfBuilt();
        var span = new TextSpanBuilder(this, kind, text);
        _spans.Add(span);
        return span;
    }

    /// <exception cref="InvalidOperationException">The text's element was already built.</exception>
    public void ThrowIfBuilt()
    {
        if (_built)
        {
            throw new InvalidOperationException("This text was already laid out; style it while the document is composed.");
        }
    }

    /// <summary>Builds the Text element, and records that a <c>PageNumberOf</c> span lists places (TC-02).</summary>
    public override Element Build(BuildContext context)
    {
        _built = true;
        if (context.Needs is { } needs && _spans.Any(span => span.Kind == TextRunKind.PageNumberOf))
        {
            needs.Places = true;
        }

        var runs = _spans.Select(span => new TextRun(span.Kind, span.Text, span.Style, span.Target)).ToList();
        // P3.14 plan, ruling 1: a text that sets nothing has no format, so it fills as before (RG-01).
        var format = ParagraphSpacing == 0 && FirstLineIndent == 0 && MaxLines is null
            ? null
            : new ParagraphFormat(ParagraphSpacing, FirstLineIndent, MaxLines ?? int.MaxValue);
        return new TextElement(runs, new TextStyle(), context.Inherited, Alignment, context.Fonts, Orphans, Widows, context.Hyphenation, context.Language, format);
    }
}
