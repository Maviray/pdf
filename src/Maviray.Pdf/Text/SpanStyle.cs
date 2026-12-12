using Maviray.Pdf.Fonts;
using Maviray.Pdf.Text.Hyphenation;

namespace Maviray.Pdf.Text;

/// <summary>
/// The values of a span that decide its geometry (spec T-14). Colour isn't one of them: a layout refers to spans by
/// index, and the drawing side looks up their colour. A style is immutable.
/// </summary>
internal sealed class SpanStyle
{
    /// <param name="font">The font, which gives every glyph of the span.</param>
    /// <param name="size">The font size in points, positive and finite.</param>
    /// <param name="lineHeight">The line height as a multiple of the size, positive and finite, or null for the font's
    /// normal line height (T-08).</param>
    /// <param name="letterSpacing">Points added after each drawn grapheme cluster but the last of a line; may be
    /// negative (T-10).</param>
    /// <param name="underline">Whether the span is underlined (T-11).</param>
    /// <param name="strikethrough">Whether the span is struck through (T-11).</param>
    /// <param name="fallbacks">The fonts a grapheme cluster falls back to, in order, when <paramref name="font"/> can't draw
    /// all of it (TX-04). None by default.</param>
    /// <param name="kerning">Whether the span is kerned by its fonts' pair adjustments (KL-02). Off by default.</param>
    /// <param name="ligatures">Whether the span forms its fonts' standard ligatures (KL-02). Off by default.</param>
    /// <param name="linked">Whether the span is a link (LK-02), so its lines measure its areas. Off by default.</param>
    /// <param name="hyphenation">The patterns its words are hyphenated by (HY-01), or null for none, the default.</param>
    /// <param name="script">Whether the span is a superscript or a subscript (SP-01). Neither by default.</param>
    /// <param name="underlineStyle">How its underline is drawn (SP-03). Solid by default.</param>
    /// <param name="strikethroughStyle">How its strikethrough is drawn (SP-03). Solid by default.</param>
    /// <param name="background">Whether the span has a background (SP-02), so its lines measure it. Off by default.</param>
    public SpanStyle(
        TrueTypeFont font,
        double size,
        double? lineHeight = null,
        double letterSpacing = 0,
        bool underline = false,
        bool strikethrough = false,
        IReadOnlyList<TrueTypeFont>? fallbacks = null,
        bool kerning = false,
        bool ligatures = false,
        bool linked = false,
        LiangPatterns? hyphenation = null,
        ScriptPosition script = ScriptPosition.None,
        TextLineStyle underlineStyle = TextLineStyle.Solid,
        TextLineStyle strikethroughStyle = TextLineStyle.Solid,
        bool background = false)
    {
        ArgumentNullException.ThrowIfNull(font);
        var fonts = new List<TrueTypeFont>(1 + (fallbacks?.Count ?? 0)) { font };
        foreach (var fallback in fallbacks ?? [])
        {
            fonts.Add(fallback ?? throw new ArgumentException("A fallback font is null.", nameof(fallbacks)));
        }

        Fonts = fonts;
        if (!double.IsFinite(size) || size <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(size), size, "The size must be a positive, finite number of points.");
        }

        if (lineHeight is { } height && (!double.IsFinite(height) || height <= 0))
        {
            throw new ArgumentOutOfRangeException(nameof(lineHeight), height, "The line height must be a positive, finite multiple of the size.");
        }

        if (!double.IsFinite(letterSpacing))
        {
            throw new ArgumentOutOfRangeException(nameof(letterSpacing), letterSpacing, "The letter spacing must be a finite number of points.");
        }

        Font = font;
        Size = size;
        LineHeight = lineHeight;
        LetterSpacing = letterSpacing;
        Underline = underline;
        Strikethrough = strikethrough;
        Kerning = kerning;
        Ligatures = ligatures;
        Linked = linked;
        Hyphenation = hyphenation;
        UnderlineStyle = underlineStyle;
        StrikethroughStyle = strikethroughStyle;
        Background = background;
        Script = script;
        (GlyphSize, Shift) = script switch
        {
            ScriptPosition.None => (size, 0),
            ScriptPosition.Superscript => Scaled(font, size, font.SuperscriptSize, font.SuperscriptOffset, 0.35, 1),
            ScriptPosition.Subscript => Scaled(font, size, font.SubscriptSize, font.SubscriptOffset, 0.15, -1),
            _ => throw new ArgumentOutOfRangeException(nameof(script), script, "The script position isn't one the library defines."),
        };
    }

    /// <summary>The font: every line metric and decoration of the span comes from it (T-08, T-11, TX-04).</summary>
    public TrueTypeFont Font { get; }

    /// <summary><see cref="Font"/>, then the fallbacks, in the order a grapheme cluster tries them (TX-04).</summary>
    public IReadOnlyList<TrueTypeFont> Fonts { get; }

    /// <summary>The font size in points: line height, letter spacing, decorations and link areas are measured at it.</summary>
    public double Size { get; }

    /// <summary>Whether the span is a superscript, a subscript or neither (SP-01).</summary>
    public ScriptPosition Script { get; }

    /// <summary>
    /// The size its glyphs are set at, in points: <see cref="Size"/> itself unless the span is a superscript or subscript,
    /// whose size comes from its first font (P3.13 plan, rulings 2 and 4).
    /// </summary>
    public double GlyphSize { get; }

    /// <summary>
    /// How far its glyphs are raised above the line's baseline, in points: positive for a superscript, negative for a
    /// subscript, and 0 for neither.
    /// </summary>
    public double Shift { get; }

    public double? LineHeight { get; }

    public double LetterSpacing { get; }

    public bool Underline { get; }

    public bool Strikethrough { get; }

    /// <summary>How the underline is drawn, when the span has one (SP-03).</summary>
    public TextLineStyle UnderlineStyle { get; }

    /// <summary>How the strikethrough is drawn, when the span has one (SP-03).</summary>
    public TextLineStyle StrikethroughStyle { get; }

    /// <summary>Whether the span is kerned (KL-02): pairs of its glyphs, in one font, by that font's layout tables.</summary>
    public bool Kerning { get; }

    /// <summary>
    /// Whether the span forms standard ligatures (KL-02): its fonts' <c>liga</c> lookups, over whole clusters of one glyph
    /// each, where no line can break. None forms with letter spacing.
    /// </summary>
    public bool Ligatures { get; }

    /// <summary>Whether the span has a background, so each line it has text on measures where it fills (SP-02).</summary>
    public bool Background { get; }

    /// <summary>Whether the span is a link, so each line it has text on measures its area (LK-02).</summary>
    public bool Linked { get; }

    /// <summary>The patterns its words are hyphenated by, after its language (HY-01), or null for none.</summary>
    public LiangPatterns? Hyphenation { get; }

    // A script's size and shift from the font's OS/2 values (P3.13 plan, rulings 2 and 4): the offset counts by its
    // magnitude, raising or lowering by direction, and a size of 0 or less, or no OS/2, takes the fallback for both:
    // 0.65 em, raised or lowered by fallbackShift em.
    private static (double GlyphSize, double Shift) Scaled(TrueTypeFont font, double size, int? glyphSize, int? offset, double fallbackShift, int direction) =>
        glyphSize is > 0 && offset is int value
            ? (glyphSize.Value * size / font.UnitsPerEm, direction * Math.Abs(value) * size / font.UnitsPerEm)
            : (0.65 * size, direction * fallbackShift * size);
}
