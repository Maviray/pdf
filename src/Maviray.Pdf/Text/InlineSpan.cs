namespace Maviray.Pdf.Text;

/// <summary>
/// An element set in a text's line (spec IE-01; P3.15 plan, ruling 1): a span of one U+FFFC, which UAX #14 breaks
/// around as an object, as wide as the element's box. Its cluster is always one of its own, draws no glyph and takes no
/// letter spacing, kerning or decoration; on a line, its run has no glyphs and starts at the box's left edge. Its style
/// gives the fonts and size of an ellipsis drawn after it.
/// </summary>
internal sealed class InlineSpan : TextSpan
{
    /// <summary>U+FFFC OBJECT REPLACEMENT CHARACTER, the text that stands for the element.</summary>
    public const char Character = (char)0xFFFC;

    private static readonly string CharacterText = new(Character, 1);

    public InlineSpan(SpanStyle style, int index, InlineAlignment alignment, double width, double height)
        : base(CharacterText, style)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        if (!Enum.IsDefined(alignment))
        {
            throw new ArgumentOutOfRangeException(nameof(alignment), alignment, "An inline alignment must be Baseline, Middle or Top.");
        }

        if (!double.IsFinite(width) || width < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), width, "A box's width must be finite and 0 or more.");
        }

        if (!double.IsFinite(height) || height < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height), height, "A box's height must be finite and 0 or more.");
        }

        Index = index;
        Alignment = alignment;
        Width = width;
        Height = height;
    }

    /// <summary>The element's index among the text's inline elements, from 0.</summary>
    public int Index { get; }

    public InlineAlignment Alignment { get; }

    /// <summary>The box's width, in points: the element's measured width.</summary>
    public double Width { get; }

    /// <summary>The box's height, in points: the element's measured height.</summary>
    public double Height { get; }
}
