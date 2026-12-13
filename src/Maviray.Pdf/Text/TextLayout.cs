namespace Maviray.Pdf.Text;

/// <summary>A prepared paragraph filled at one width (spec T-14). It is immutable.</summary>
internal sealed class TextLayout(PreparedParagraph source, double width, double height, IReadOnlyList<TextLine> lines)
{
    /// <summary>The paragraph this is a layout of, whose text the lines' ranges refer to.</summary>
    public PreparedParagraph Source { get; } = source;

    /// <summary>
    /// The widest line's width, its first-line indent included (P3.14 plan, ruling 4). Filling again at this width, with
    /// the same limit, gives the same lines, when no line overflowed.
    /// </summary>
    public double Width { get; } = width;

    /// <summary>
    /// The last line's top plus its height: the lines' heights, summed, and the paragraph spacing between them (PA-01;
    /// P3.14 plan, ruling 3). 0 with no line.
    /// </summary>
    public double Height { get; } = height;

    public IReadOnlyList<TextLine> Lines { get; } = lines;
}
