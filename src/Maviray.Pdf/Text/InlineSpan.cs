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

        // Ruling 4: the font's OS/2.sxHeight at the span's size, not its glyph size, or half an em, as CSS's ex unit.
        var font = style.Font;
        XHeight = font.XHeight is > 0 ? font.XHeight.Value * style.Size / font.UnitsPerEm : style.Size / 2;
    }

    /// <summary>The element's index among the text's inline elements, from 0.</summary>
    public int Index { get; }

    public InlineAlignment Alignment { get; }

    /// <summary>The box's width, in points: the element's measured width.</summary>
    public double Width { get; }

    /// <summary>The box's height, in points: the element's measured height.</summary>
    public double Height { get; }

    /// <summary>
    /// The span's x-height in points, which a <see cref="InlineAlignment.Middle"/> box is centred half of above the
    /// baseline: its font's <c>OS/2.sxHeight</c> at its <see cref="SpanStyle.Size"/>, or half an em when the font has
    /// none, or one of 0 or less (P3.15 plan, ruling 4).
    /// </summary>
    public double XHeight { get; }

    /// <summary>How far the box's top is below the top of <paramref name="line"/>, a line it is on (ruling 4).</summary>
    public double TopIn(TextLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return Alignment switch
        {
            InlineAlignment.Baseline => line.Baseline - Height,
            InlineAlignment.Middle => line.Baseline - (XHeight / 2) - (Height / 2),
            _ => 0,
        };
    }
}
