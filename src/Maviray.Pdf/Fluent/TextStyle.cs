using Maviray.Pdf.Text;

namespace Maviray.Pdf;

/// <summary>
/// How text looks: its font family, size, weight and style, colour, superscript or subscript, background, underline and
/// strikethrough with their styles and colours, letter spacing, line height, kerning, ligatures, language and
/// hyphenation. A style is immutable: each method returns a new one. A value that isn't set is inherited, from the span
/// to the Text element, to the nearest container's default style, to the page's, and last to the built-in default: Noto
/// Sans, 12 pt, weight 400, upright, black, on the baseline, with no background and no decoration, no letter spacing,
/// the font's normal line height, kerned, with standard ligatures, in the document's language, and hyphenated where it
/// has patterns.
/// </summary>
public sealed class TextStyle
{
    private const double MaxSize = 1000;

    // True only for a style the public constructor made, which sets no value. Every other is made by a method that sets
    // one, or by Over.
    private readonly bool _setsNothing;

    /// <summary>Creates a style that sets nothing, so it inherits every value.</summary>
    public TextStyle()
    {
        _setsNothing = true;
    }

    private TextStyle(TextStyle source)
    {
        Family = source.Family;
        Fallbacks = source.Fallbacks;
        Size = source.Size;
        WeightValue = source.WeightValue;
        IsItalic = source.IsItalic;
        Color = source.Color;
        IsUnderlined = source.IsUnderlined;
        IsStruckThrough = source.IsStruckThrough;
        Script = source.Script;
        UnderlineLook = source.UnderlineLook;
        StrikethroughLook = source.StrikethroughLook;
        HasBackground = source.HasBackground;
        Background = source.Background;
        LetterSpacingEm = source.LetterSpacingEm;
        LineHeightMultiple = source.LineHeightMultiple;
        IsKerned = source.IsKerned;
        IsLigated = source.IsLigated;
        LanguageTag = source.LanguageTag;
        IsHyphenated = source.IsHyphenated;
    }

    internal string? Family { get; private init; }

    /// <summary>The families each character falls back to, set with <see cref="Family"/> and inherited with it (TX-04).</summary>
    internal IReadOnlyList<string>? Fallbacks { get; private init; }

    internal double? Size { get; private init; }

    internal int? WeightValue { get; private init; }

    internal bool? IsItalic { get; private init; }

    internal Color? Color { get; private init; }

    internal bool? IsUnderlined { get; private init; }

    internal bool? IsStruckThrough { get; private init; }

    /// <summary>The underline's style and colour, set together and inherited together, a null colour being the text's
    /// (SP-03; P3.13 plan, ruling 8).</summary>
    internal (TextLineStyle Style, Color? Color)? UnderlineLook { get; private init; }

    /// <summary>The strikethrough's style and colour, as <see cref="UnderlineLook"/>.</summary>
    internal (TextLineStyle Style, Color? Color)? StrikethroughLook { get; private init; }

    /// <summary>Whether the style sets a background, a null one included (SP-02; P3.13 plan, ruling 8).</summary>
    internal bool HasBackground { get; private init; }

    /// <summary>The background colour, or null for none, when <see cref="HasBackground"/> is set.</summary>
    internal Color? Background { get; private init; }

    /// <summary>Superscript, subscript or neither, as one value: the nearer style's wins (SP-01).</summary>
    internal ScriptPosition? Script { get; private init; }

    internal double? LetterSpacingEm { get; private init; }

    internal double? LineHeightMultiple { get; private init; }

    internal bool? IsKerned { get; private init; }

    internal bool? IsLigated { get; private init; }

    /// <summary>The text's language, a BCP 47 tag, or null for the document's (HY-01).</summary>
    internal string? LanguageTag { get; private init; }

    internal bool? IsHyphenated { get; private init; }

    /// <summary>
    /// The font family, as registered in the document's font registry, with no fallback families: the family replaces
    /// an inherited one together with its fallbacks.
    /// </summary>
    /// <param name="family">The family's name, such as <c>Noto Sans</c>.</param>
    /// <exception cref="ArgumentException"><paramref name="family"/> is blank.</exception>
    public TextStyle FontFamily(string family)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(family);
        return new(this) { Family = family, Fallbacks = [] };
    }

    /// <summary>
    /// The font family and the families its characters fall back to, in order, each as registered in the document's
    /// font registry. Each character, with any marks on it, comes from the first family that has all of it, in the
    /// nearest face for the style's weight and slant; one that no family has draws as <paramref name="family"/>'s empty
    /// box. Line height, underline and strikethrough come from <paramref name="family"/> alone, so a fallback doesn't
    /// change the spacing of lines. The family and its fallbacks are inherited as one value: a style that sets a
    /// family sets its fallbacks with it, or none.
    /// </summary>
    /// <param name="family">The family's name, such as <c>Noto Sans</c>.</param>
    /// <param name="fallbacks">The fallback families' names, in the order they are tried, such as <c>DejaVu Sans</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="fallbacks"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="family"/>, or a name in <paramref name="fallbacks"/>, is null or blank.</exception>
    public TextStyle FontFamily(string family, params string[] fallbacks)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(family);
        ArgumentNullException.ThrowIfNull(fallbacks);
        foreach (var fallback in fallbacks)
        {
            if (string.IsNullOrWhiteSpace(fallback))
            {
                throw new ArgumentException("A fallback family is null or blank.", nameof(fallbacks));
            }
        }

        return new(this) { Family = family, Fallbacks = [.. fallbacks] };
    }

    /// <summary>The font size.</summary>
    /// <param name="size">The size in points, greater than 0 and at most 1,000.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="size"/> is 0 or less, above 1,000, or not a number.</exception>
    public TextStyle FontSize(double size)
    {
        if (!(size > 0 && size <= MaxSize))
        {
            throw new ArgumentOutOfRangeException(nameof(size), size, "A font size must be greater than 0 points and at most 1,000.");
        }

        return new(this) { Size = size };
    }

    /// <summary>The font weight, which chooses the family's face (CSS Fonts Level 4).</summary>
    /// <param name="weight">The weight, from 1 to 1,000.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="weight"/> isn't from 1 to 1,000.</exception>
    public TextStyle Weight(FontWeight weight)
    {
        if ((int)weight is < 1 or > 1000)
        {
            throw new ArgumentOutOfRangeException(nameof(weight), weight, "A weight must be from 1 to 1,000.");
        }

        return new(this) { WeightValue = (int)weight };
    }

    /// <summary>The bold weight, 700.</summary>
    public TextStyle Bold() => Weight(FontWeight.Bold);

    /// <summary>Italic, or upright to undo an inherited italic.</summary>
    /// <param name="value">True for italic, false for upright.</param>
    public TextStyle Italic(bool value = true) => new(this) { IsItalic = value };

    /// <summary>The text's colour.</summary>
    /// <param name="color">The colour.</param>
    public TextStyle FontColor(Color color) => new(this) { Color = color };

    /// <summary>
    /// An underline, or none to undo an inherited one. The line keeps its style and colour, its own or inherited, so
    /// <c>Underline(false)</c> then <c>Underline()</c> draws it as before.
    /// </summary>
    /// <param name="value">True to underline, false for none.</param>
    public TextStyle Underline(bool value = true) => new(this) { IsUnderlined = value };

    /// <summary>
    /// An underline in a style, <see cref="TextLineStyle.Solid"/>, <see cref="TextLineStyle.Double"/>,
    /// <see cref="TextLineStyle.Dotted"/>, <see cref="TextLineStyle.Dashed"/> or <see cref="TextLineStyle.Wavy"/>, and a
    /// colour. Without a colour, the line takes the text's, even where an outer style gives the underline a colour of
    /// its own. A double or wavy line that reaches past the text's line makes it grow.
    /// </summary>
    /// <param name="style">The line's style.</param>
    /// <param name="color">The line's colour, or null for the text's.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="style"/> isn't a <see cref="TextLineStyle"/>.</exception>
    public TextStyle Underline(TextLineStyle style, Color? color = null) =>
        new(this) { IsUnderlined = true, UnderlineLook = (Checked(style), color) };

    /// <summary>
    /// A line through the text, or none to undo an inherited one. The line keeps its style and colour, its own or
    /// inherited, so <c>Strikethrough(false)</c> then <c>Strikethrough()</c> draws it as before.
    /// </summary>
    /// <param name="value">True to strike through, false for none.</param>
    public TextStyle Strikethrough(bool value = true) => new(this) { IsStruckThrough = value };

    /// <summary>
    /// A line through the text in a style, <see cref="TextLineStyle.Solid"/>, <see cref="TextLineStyle.Double"/>,
    /// <see cref="TextLineStyle.Dotted"/>, <see cref="TextLineStyle.Dashed"/> or <see cref="TextLineStyle.Wavy"/>, and a
    /// colour. Without a colour, the line takes the text's, even where an outer style gives the strikethrough a
    /// colour of its own. A double or wavy line that reaches past the text's line makes it grow.
    /// </summary>
    /// <param name="style">The line's style.</param>
    /// <param name="color">The line's colour, or null for the text's.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="style"/> isn't a <see cref="TextLineStyle"/>.</exception>
    public TextStyle Strikethrough(TextLineStyle style, Color? color = null) =>
        new(this) { IsStruckThrough = true, StrikethroughLook = (Checked(style), color) };

    /// <summary>
    /// Superscript: the text set smaller and raised, by its font's superscript size and offset, or else at 0.65 em and
    /// raised 0.35 em. A later <see cref="Subscript(bool)"/> replaces it, and <c>false</c> returns the text to the
    /// baseline, undoing an inherited superscript or subscript. The line grows to make room for it. An underline or
    /// strikethrough of the text stays on the baseline, at the text's full size.
    /// </summary>
    /// <param name="value">True for superscript, false for text on the baseline.</param>
    public TextStyle Superscript(bool value = true) => new(this) { Script = value ? ScriptPosition.Superscript : ScriptPosition.None };

    /// <summary>
    /// Subscript: the text set smaller and lowered, by its font's subscript size and offset, or else at 0.65 em and
    /// lowered 0.15 em. A later <see cref="Superscript(bool)"/> replaces it, and <c>false</c> returns the text to the
    /// baseline, undoing an inherited superscript or subscript. The line grows to make room for it. An underline or
    /// strikethrough of the text stays on the baseline, at the text's full size.
    /// </summary>
    /// <param name="value">True for subscript, false for text on the baseline.</param>
    public TextStyle Subscript(bool value = true) => new(this) { Script = value ? ScriptPosition.Subscript : ScriptPosition.None };

    /// <summary>
    /// A background colour, filled behind the text from its ascent to its descent, within its line. Each line the text
    /// is on has its own, without the space the line breaks at. A superscript's or subscript's background is the one
    /// its text would have on the baseline. <c>null</c> removes an inherited background.
    /// </summary>
    /// <param name="color">The colour, or null for none.</param>
    public TextStyle BackgroundColor(Color? color) => new(this) { HasBackground = true, Background = color };

    /// <summary>Space added after each character but the last of a line, as a fraction of the font size.</summary>
    /// <param name="em">The spacing in em, such as 0.05. It may be negative.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="em"/> isn't a finite number.</exception>
    public TextStyle LetterSpacing(double em)
    {
        if (!double.IsFinite(em))
        {
            throw new ArgumentOutOfRangeException(nameof(em), em, "Letter spacing must be a finite number of em.");
        }

        return new(this) { LetterSpacingEm = em };
    }

    /// <summary>The line height, as a multiple of the font size.</summary>
    /// <param name="multiple">The multiple, such as 1.2: positive and finite.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="multiple"/> isn't positive and finite.</exception>
    public TextStyle LineHeight(double multiple)
    {
        if (!(double.IsFinite(multiple) && multiple > 0))
        {
            throw new ArgumentOutOfRangeException(nameof(multiple), multiple, "A line height must be a positive, finite multiple of the size.");
        }

        return new(this) { LineHeightMultiple = multiple };
    }

    /// <summary>
    /// Kerning, on by default, or none: pairs of letters, such as <c>AV</c> and <c>To</c>, set as the font's designer
    /// spaced them, from its OpenType <c>kern</c> feature or its <c>kern</c> table. A font without either draws unkerned.
    /// Pairs aren't kerned across a change of span or font.
    /// </summary>
    /// <param name="value">True to kern, false for none.</param>
    public TextStyle Kerning(bool value = true) => new(this) { IsKerned = value };

    /// <summary>
    /// Standard ligatures, on by default, or none: letters such as <c>fi</c>, <c>fl</c>, <c>ff</c>, <c>ffi</c> and
    /// <c>ffl</c> drawn as one glyph where the font has one, from its OpenType <c>liga</c> feature. A font without them
    /// draws its letters one by one. A ligature copies out, and is found by search, as its letters. None forms across a
    /// change of span or font, where a line can break, or with letter spacing, and U+200C ZERO WIDTH NON-JOINER between
    /// two letters keeps them apart, as in a compound such as <c>Auf&#x200C;lage</c>.
    /// </summary>
    /// <param name="value">True for ligatures, false for none.</param>
    public TextStyle Ligatures(bool value = true) => new(this) { IsLigated = value };

    /// <summary>
    /// The text's language, as a BCP 47 tag such as <c>de-DE</c>. Unless a style sets one, text is in the document's
    /// language, from its metadata. Text in a language whose patterns the document's <see cref="HyphenationRegistry"/>
    /// holds is hyphenated: a word that doesn't fit at a line's end is split at one of its patterns' points, with a hyphen
    /// that copies out as U+00AD SOFT HYPHEN. Only the tag's syntax is checked.
    /// </summary>
    /// <param name="tag">The tag: letters and digits in hyphen-separated parts of 1 to 8 characters.</param>
    /// <exception cref="ArgumentNullException"><paramref name="tag"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="tag"/> isn't a BCP 47 tag by its syntax.</exception>
    public TextStyle Language(string tag)
    {
        LanguageTags.ThrowIfInvalid(tag, nameof(tag));
        return new(this) { LanguageTag = tag };
    }

    /// <summary>
    /// Hyphenation, on by default wherever the text's language has registered patterns, or none. <c>Hyphenate(false)</c>
    /// keeps a style's words whole; <c>Hyphenate()</c> undoes an inherited <c>Hyphenate(false)</c>.
    /// </summary>
    /// <param name="value">True to hyphenate, false for none.</param>
    public TextStyle Hyphenate(bool value = true) => new(this) { IsHyphenated = value };

    private static TextLineStyle Checked(TextLineStyle style, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(style))] string? name = null) =>
        Enum.IsDefined(style)
            ? style
            : throw new ArgumentOutOfRangeException(name, style, "A line style must be Solid, Double, Dotted, Dashed or Wavy.");

    /// <summary>
    /// This style, with every value it doesn't set taken from <paramref name="parent"/>. Where either sets nothing,
    /// it's the other, kept rather than copied, so a span or element without a style of its own makes none (#153's
    /// review).
    /// </summary>
    internal TextStyle Over(TextStyle parent)
    {
        ArgumentNullException.ThrowIfNull(parent);
        if (_setsNothing)
        {
            return parent;
        }

        if (parent._setsNothing)
        {
            return this;
        }

        return new(this)
        {
            Family = Family ?? parent.Family,
            Fallbacks = Family is null ? parent.Fallbacks : Fallbacks,
            Size = Size ?? parent.Size,
            WeightValue = WeightValue ?? parent.WeightValue,
            IsItalic = IsItalic ?? parent.IsItalic,
            Color = Color ?? parent.Color,
            IsUnderlined = IsUnderlined ?? parent.IsUnderlined,
            IsStruckThrough = IsStruckThrough ?? parent.IsStruckThrough,
            Script = Script ?? parent.Script,
            UnderlineLook = UnderlineLook ?? parent.UnderlineLook,
            StrikethroughLook = StrikethroughLook ?? parent.StrikethroughLook,
            HasBackground = HasBackground || parent.HasBackground,
            Background = HasBackground ? Background : parent.Background,
            LetterSpacingEm = LetterSpacingEm ?? parent.LetterSpacingEm,
            LineHeightMultiple = LineHeightMultiple ?? parent.LineHeightMultiple,
            IsKerned = IsKerned ?? parent.IsKerned,
            IsLigated = IsLigated ?? parent.IsLigated,
            LanguageTag = LanguageTag ?? parent.LanguageTag,
            IsHyphenated = IsHyphenated ?? parent.IsHyphenated,
        };
    }
}
