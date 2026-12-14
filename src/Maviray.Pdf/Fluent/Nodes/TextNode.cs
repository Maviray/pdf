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
    private static readonly ParagraphFormat Unset = new();

    private readonly List<TextSpanBuilder> _spans = [];

    // IE-01: each inline element's container and alignment, with the number of spans before it, in call order; made at
    // the first, so a text without one holds nothing more (P3.15 plan, ruling 7).
    private List<(int Spans, ContainerSlot Slot, InlineAlignment Alignment)>? _inlines;
    private bool _built;

    public TextAlignment Alignment { get; set; } = TextAlignment.Left;

    /// <summary>The fewest lines left at the foot of a page when the text splits there (TX-03).</summary>
    public int Orphans { get; set; } = 2;

    /// <summary>The fewest lines carried to the head of the next page (TX-03).</summary>
    public int Widows { get; set; } = 2;

    /// <summary>How its paragraphs are set (PA-01, PA-02): each value at its default until the builder sets it.</summary>
    public ParagraphFormat Format { get; set; } = Unset;

    public TextSpanBuilder Add(TextRunKind kind, string text)
    {
        ThrowIfBuilt();
        var span = new TextSpanBuilder(this, kind, text);
        _spans.Add(span);
        return span;
    }

    /// <summary>An element set in the text after the spans added so far, and its container (IE-01).</summary>
    /// <exception cref="InvalidOperationException">The text's element was already built.</exception>
    public ContainerSlot AddInline(InlineAlignment alignment)
    {
        ThrowIfBuilt();
        var slot = new ContainerSlot();
        (_inlines ??= []).Add((_spans.Count, slot, alignment));
        return slot;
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
        var inlines = _inlines is null ? null : Inlines(runs, context);
        // P3.14 plan, ruling 1: a text that sets nothing, or sets each value to its default, has no format, so it fills as
        // before (RG-01).
        var format = Format == Unset ? null : Format;
        return new TextElement(runs, new TextStyle(), context.Inherited, Alignment, context.Fonts, Orphans, Widows, context.Hyphenation, context.Language, format, inlines);
    }

    /// <summary>
    /// Puts an <see cref="TextRunKind.Inline"/> run into <paramref name="runs"/> for each inline element, after the spans
    /// added before it, and builds the elements with the text's context, in order (IE-01).
    /// </summary>
    private List<TextInline> Inlines(List<TextRun> runs, BuildContext context)
    {
        var inlines = new List<TextInline>(_inlines!.Count);
        for (var n = _inlines.Count - 1; n >= 0; n--)
        {
            runs.Insert(_inlines[n].Spans, new TextRun(TextRunKind.Inline, "", new TextStyle()));
        }

        foreach (var (_, slot, alignment) in _inlines)
        {
            inlines.Add(new TextInline(slot.Build(context), alignment));
        }

        return inlines;
    }
}
