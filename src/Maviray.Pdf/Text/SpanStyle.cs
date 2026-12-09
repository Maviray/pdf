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
        LiangPatterns? hyphenation = null)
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
    }

    /// <summary>The font: every line metric and decoration of the span comes from it (T-08, T-11, TX-04).</summary>
    public TrueTypeFont Font { get; }

    /// <summary><see cref="Font"/>, then the fallbacks, in the order a grapheme cluster tries them (TX-04).</summary>
    public IReadOnlyList<TrueTypeFont> Fonts { get; }

    public double Size { get; }

    public double? LineHeight { get; }

    public double LetterSpacing { get; }

    public bool Underline { get; }

    public bool Strikethrough { get; }

    /// <summary>Whether the span is kerned (KL-02): pairs of its glyphs, in one font, by that font's layout tables.</summary>
    public bool Kerning { get; }

    /// <summary>
    /// Whether the span forms standard ligatures (KL-02): its fonts' <c>liga</c> lookups, over whole clusters of one glyph
    /// each, where no line can break. None forms with letter spacing.
    /// </summary>
    public bool Ligatures { get; }

    /// <summary>Whether the span is a link, so each line it has text on measures its area (LK-02).</summary>
    public bool Linked { get; }

    /// <summary>The patterns its words are hyphenated by, after its language (HY-01), or null for none.</summary>
    public LiangPatterns? Hyphenation { get; }
}
