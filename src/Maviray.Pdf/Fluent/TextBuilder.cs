using Maviray.Pdf.Elements;
using Maviray.Pdf.Fluent.Nodes;
using Maviray.Pdf.Text;

namespace Maviray.Pdf;

/// <summary>
/// Builds a paragraph of spans: text, the page number, the page count and a section's page, how its lines are aligned,
/// and how many of them it keeps on each side of a page break.
/// </summary>
public sealed class TextBuilder
{
    private readonly TextNode _node;

    internal TextBuilder(TextNode node) => _node = node;

    /// <summary>A span of text.</summary>
    /// <param name="text">The text; a line feed starts a new line.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    public TextSpanBuilder Span(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return _node.Add(TextRunKind.Text, text);
    }

    /// <summary>
    /// A span that shows the number of the page it is drawn on, in its numbering's format: counted through the whole
    /// document, unless a page set restarts the numbering with <see cref="PageBuilder.PageNumbers"/>.
    /// </summary>
    public TextSpanBuilder PageNumber() => _node.Add(TextRunKind.PageNumber, "");

    /// <summary>
    /// A span that shows the number of the last page of its page's numbering, in its format: the document's page count,
    /// unless a page set restarts the numbering with <see cref="PageBuilder.PageNumbers"/>. Then it is the number of the
    /// last page of the page's run, which ends where the next restart begins, or with the document: <c>ii</c> in front
    /// matter numbered <c>i</c>, <c>ii</c>.
    /// </summary>
    public TextSpanBuilder PageCount() => _node.Add(TextRunKind.PageCount, "");

    /// <summary>
    /// A span that shows the number of the page the section <paramref name="name"/> is on, where its child is first drawn,
    /// as that page's numbering shows it: <c>ii</c> in front matter numbered in Roman numerals, <c>12</c> in the body.
    /// The document runs layout passes to find it; a name no drawn section has makes generating the document throw
    /// <see cref="LayoutException"/>. Chain <see cref="TextSpanBuilder.Link"/> to make the number a link to the section.
    /// </summary>
    /// <param name="name">The section's name, by <see cref="ContainerExtensions.Section"/>'s rule.</param>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> breaks the rule for a section's name.</exception>
    public TextSpanBuilder PageNumberOf(string name)
    {
        SectionName.Check(name, nameof(name));
        return _node.Add(TextRunKind.PageNumberOf, name);
    }

    /// <summary>Lines start at the left edge, the default.</summary>
    public TextBuilder AlignLeft() => Align(TextAlignment.Left);

    /// <summary>Lines are centred.</summary>
    public TextBuilder AlignCenter() => Align(TextAlignment.Center);

    /// <summary>Lines end at the right edge.</summary>
    public TextBuilder AlignRight() => Align(TextAlignment.Right);

    /// <summary>
    /// Lines reach both edges: the spaces between the words of each line share what the line lacks of the width. The
    /// last line, a line that ends at a line feed, and a line with no space between words start at the left edge.
    /// </summary>
    public TextBuilder Justify() => Align(TextAlignment.Justify);

    /// <summary>
    /// The fewest lines the paragraph leaves at the foot of a page when it splits there: 2 unless set. A paragraph that
    /// would leave fewer moves to the next page whole, unless the page can place nothing else.
    /// </summary>
    /// <param name="lines">At least 1; 1 lets the paragraph leave a single line.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="lines"/> is less than 1.</exception>
    public TextBuilder Orphans(int lines)
    {
        _node.Orphans = Lines(lines);
        return this;
    }

    /// <summary>
    /// The fewest lines the paragraph carries to the head of the next page when it splits: 2 unless set. When fewer would
    /// go on, more lines move with them, unless the page can place nothing else.
    /// </summary>
    /// <param name="lines">At least 1; 1 lets a single line go on alone.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="lines"/> is less than 1.</exception>
    public TextBuilder Widows(int lines)
    {
        _node.Widows = Lines(lines);
        return this;
    }

    private int Lines(int lines)
    {
        if (lines < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(lines), lines, "A paragraph keeps at least one line on each side of a page break.");
        }

        _node.ThrowIfBuilt();
        return lines;
    }

    private TextBuilder Align(TextAlignment alignment)
    {
        _node.ThrowIfBuilt();
        _node.Alignment = alignment;
        return this;
    }
}
