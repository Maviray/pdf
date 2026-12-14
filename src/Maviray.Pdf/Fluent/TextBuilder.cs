using Maviray.Pdf.Elements;
using Maviray.Pdf.Fluent.Nodes;
using Maviray.Pdf.Text;

namespace Maviray.Pdf;

/// <summary>
/// Builds a text of spans: text, the page number, the page count and a section's page, and elements set in its lines;
/// how its lines are aligned, how its paragraphs are set, and how many of its lines it keeps on each side of a page
/// break. A line feed, or any other forced line break but U+2028, ends a paragraph of the text; U+2028 breaks a line
/// inside one.
/// </summary>
public sealed class TextBuilder
{
    private readonly TextNode _node;

    internal TextBuilder(TextNode node) => _node = node;

    /// <summary>A span of text.</summary>
    /// <param name="text">The text; a line feed ends a paragraph, and U+2028 starts a new line in the same one.</param>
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

    /// <summary>
    /// An element set in the text where this is called, between the spans before and after it, as a word: an image, a
    /// framed box, or any other content of the container it returns. It is as wide as it measures with no limit, or as
    /// the text's narrowest line where that is narrower, a paragraph's first after its indent: an image without a size
    /// is its own size, shrunk to fit. One that can't be that narrow, such as one of a fixed width, is measured at the
    /// text's width, and takes a line it fits. Its height has no limit, and it must fit in full. A line may break
    /// before and after it, as Unicode's line breaking allows around an object, but never inside it, and the spaces
    /// around it are the text's own. It isn't hyphenated, letter-spaced, underlined, struck through or given a
    /// background; justification stretches the spaces around it. Its box's extent above and below the baseline counts
    /// toward its line's height, and it is drawn on the page its line is drawn on, with that page's context. Nothing of
    /// the text copies out for it; text it draws copies out as its own. Its path is the text's, then <c>Inline n</c>,
    /// counted from 1 in the text.
    /// </summary>
    /// <param name="alignment">Where it stands in its line: on the baseline, the default, centred half an x-height above
    /// it, or from the line's top.</param>
    /// <returns>The element's container. Left empty, the element is a box of 0 by 0.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="alignment"/> isn't defined.</exception>
    /// <exception cref="InvalidOperationException">The text was already laid out.</exception>
    public IContainer Inline(InlineAlignment alignment = InlineAlignment.Baseline)
    {
        if (!Enum.IsDefined(alignment))
        {
            throw new ArgumentOutOfRangeException(nameof(alignment), alignment, "An inline alignment must be Baseline, Middle or Top.");
        }

        return _node.AddInline(alignment);
    }

    /// <summary>Lines start at the left edge, the default.</summary>
    public TextBuilder AlignLeft() => Align(TextAlignment.Left);

    /// <summary>Lines are centred.</summary>
    public TextBuilder AlignCenter() => Align(TextAlignment.Center);

    /// <summary>Lines end at the right edge.</summary>
    public TextBuilder AlignRight() => Align(TextAlignment.Right);

    /// <summary>
    /// Lines reach both edges: the spaces between the words of each line share what the line lacks of the width. Each
    /// paragraph's last line, a line that ends at U+2028, and a line with no space between words start at the left edge.
    /// </summary>
    public TextBuilder Justify() => Align(TextAlignment.Justify);

    /// <summary>
    /// The space below each paragraph of the text but the last: 0 unless set. A paragraph ends at a line feed, or at any
    /// other forced line break but U+2028, which breaks a line inside its paragraph. Where a page breaks after a
    /// paragraph, the space isn't carried to the next page.
    /// </summary>
    /// <param name="spacing">The spacing in points, zero or more and finite.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="spacing"/> is negative or not finite.</exception>
    public TextBuilder ParagraphSpacing(double spacing) => ParagraphSpacing(spacing, Unit.Point);

    /// <summary>
    /// The space below each paragraph of the text but the last: 0 unless set. A paragraph ends at a line feed, or at any
    /// other forced line break but U+2028, which breaks a line inside its paragraph. Where a page breaks after a
    /// paragraph, the space isn't carried to the next page.
    /// </summary>
    /// <param name="spacing">The spacing, zero or more and finite.</param>
    /// <param name="unit">The spacing's unit.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="spacing"/> is negative or not finite, or <paramref name="unit"/> isn't defined.</exception>
    public TextBuilder ParagraphSpacing(double spacing, Unit unit)
    {
        var points = Units.ToPoints(spacing, unit, nameof(spacing));
        _node.ThrowIfBuilt();
        _node.Format = _node.Format with { Spacing = points };
        return this;
    }

    /// <summary>
    /// How far the first line of each paragraph of the text starts to the right, and so how much shorter it is: 0 unless
    /// set. A justified first line is justified in what is left. Only left-aligned and justified text is indented;
    /// centred and right-aligned text ignores it. A line that continues a paragraph on a new page isn't indented.
    /// </summary>
    /// <param name="indent">The indent in points, zero or more and finite.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="indent"/> is negative or not finite.</exception>
    public TextBuilder FirstLineIndent(double indent) => FirstLineIndent(indent, Unit.Point);

    /// <summary>
    /// How far the first line of each paragraph of the text starts to the right, and so how much shorter it is: 0 unless
    /// set. A justified first line is justified in what is left. Only left-aligned and justified text is indented;
    /// centred and right-aligned text ignores it. A line that continues a paragraph on a new page isn't indented.
    /// </summary>
    /// <param name="indent">The indent, zero or more and finite.</param>
    /// <param name="unit">The indent's unit.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="indent"/> is negative or not finite, or <paramref name="unit"/> isn't defined.</exception>
    public TextBuilder FirstLineIndent(double indent, Unit unit)
    {
        var points = Units.ToPoints(indent, unit, nameof(indent));
        _node.ThrowIfBuilt();
        _node.Format = _node.Format with { Indent = points };
        return this;
    }

    /// <summary>
    /// The most lines the text draws, over all its paragraphs and pages. When text is left over, its last line ends in
    /// an ellipsis, U+2026, or three full stops in a font without it: whole characters are dropped from that line's end
    /// until the ellipsis fits, and the line isn't justified. In a font with neither, the line just ends, unjustified and
    /// without a hyphen. Blank lines left over are dropped without one. Widows and orphans count the lines kept.
    /// </summary>
    /// <param name="lines">At least 1.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="lines"/> is less than 1.</exception>
    public TextBuilder MaxLines(int lines)
    {
        if (lines < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(lines), lines, "A text keeps at least one line.");
        }

        _node.ThrowIfBuilt();
        _node.Format = _node.Format with { MaxLines = lines };
        return this;
    }

    /// <summary>
    /// The fewest lines the text leaves at the foot of a page when it splits there: 2 unless set. A text that would
    /// leave fewer moves to the next page whole, unless the page can place nothing else.
    /// </summary>
    /// <param name="lines">At least 1; 1 lets the text leave a single line.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="lines"/> is less than 1.</exception>
    public TextBuilder Orphans(int lines)
    {
        _node.Orphans = Lines(lines);
        return this;
    }

    /// <summary>
    /// The fewest lines the text carries to the head of the next page when it splits: 2 unless set. When fewer would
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
            throw new ArgumentOutOfRangeException(nameof(lines), lines, "A text keeps at least one line on each side of a page break.");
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
