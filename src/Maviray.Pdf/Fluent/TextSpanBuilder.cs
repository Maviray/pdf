using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Fluent.Nodes;

namespace Maviray.Pdf;

/// <summary>
/// Styles one span of text. Each call sets one value of the span's style, over the style it inherits, and returns the
/// builder. A span can only be styled while its document is being composed.
/// </summary>
public sealed class TextSpanBuilder
{
    private readonly TextNode _node;

    internal TextSpanBuilder(TextNode node, TextRunKind kind, string text)
    {
        _node = node;
        Kind = kind;
        Text = text;
    }

    internal TextRunKind Kind { get; }

    internal string Text { get; }

    internal TextStyle Style { get; private set; } = new();

    /// <summary>Where the span links to, or null (spec LK-02).</summary>
    internal LinkTarget? Target { get; private set; }

    /// <summary>The span's font family, as registered in the document's font registry.</summary>
    /// <param name="family">The family's name.</param>
    /// <exception cref="ArgumentException"><paramref name="family"/> is blank.</exception>
    public TextSpanBuilder FontFamily(string family) => Set(Style.FontFamily(family));

    /// <summary>
    /// The span's font family and the families its characters fall back to, in order, as
    /// <see cref="TextStyle.FontFamily(string, string[])"/> describes them.
    /// </summary>
    /// <param name="family">The family's name.</param>
    /// <param name="fallbacks">The fallback families' names, in the order they are tried.</param>
    /// <exception cref="ArgumentNullException"><paramref name="fallbacks"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="family"/>, or a name in <paramref name="fallbacks"/>, is null or blank.</exception>
    public TextSpanBuilder FontFamily(string family, params string[] fallbacks) => Set(Style.FontFamily(family, fallbacks));

    /// <summary>The span's font size.</summary>
    /// <param name="size">The size in points, greater than 0 and at most 1,000.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="size"/> is out of range.</exception>
    public TextSpanBuilder FontSize(double size) => Set(Style.FontSize(size));

    /// <summary>The span's font weight.</summary>
    /// <param name="weight">The weight, from 1 to 1,000.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="weight"/> is out of range.</exception>
    public TextSpanBuilder Weight(FontWeight weight) => Set(Style.Weight(weight));

    /// <summary>The bold weight, 700.</summary>
    public TextSpanBuilder Bold() => Set(Style.Bold());

    /// <summary>Italic, or upright to undo an inherited italic.</summary>
    /// <param name="value">True for italic, false for upright.</param>
    public TextSpanBuilder Italic(bool value = true) => Set(Style.Italic(value));

    /// <summary>The span's colour.</summary>
    /// <param name="color">The colour.</param>
    public TextSpanBuilder FontColor(Color color) => Set(Style.FontColor(color));

    /// <summary>An underline, or none to undo an inherited one.</summary>
    /// <param name="value">True to underline, false for none.</param>
    public TextSpanBuilder Underline(bool value = true) => Set(Style.Underline(value));

    /// <summary>An underline in a style and colour, as <see cref="TextStyle.Underline(TextLineStyle, Color?)"/>
    /// describes it.</summary>
    /// <param name="style">The line's style.</param>
    /// <param name="color">The line's colour, or null for the text's.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="style"/> isn't a <see cref="TextLineStyle"/>.</exception>
    public TextSpanBuilder Underline(TextLineStyle style, Color? color = null) => Set(Style.Underline(style, color));

    /// <summary>A line through the text, or none to undo an inherited one.</summary>
    /// <param name="value">True to strike through, false for none.</param>
    public TextSpanBuilder Strikethrough(bool value = true) => Set(Style.Strikethrough(value));

    /// <summary>A line through the text in a style and colour, as
    /// <see cref="TextStyle.Strikethrough(TextLineStyle, Color?)"/> describes it.</summary>
    /// <param name="style">The line's style.</param>
    /// <param name="color">The line's colour, or null for the text's.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="style"/> isn't a <see cref="TextLineStyle"/>.</exception>
    public TextSpanBuilder Strikethrough(TextLineStyle style, Color? color = null) => Set(Style.Strikethrough(style, color));

    /// <summary>A background colour, or none, as <see cref="TextStyle.BackgroundColor(Color?)"/> describes it.</summary>
    /// <param name="color">The colour, or null for none.</param>
    public TextSpanBuilder BackgroundColor(Color? color) => Set(Style.BackgroundColor(color));

    /// <summary>Superscript, or text on the baseline, as <see cref="TextStyle.Superscript(bool)"/> describes it.</summary>
    /// <param name="value">True for superscript, false for text on the baseline.</param>
    public TextSpanBuilder Superscript(bool value = true) => Set(Style.Superscript(value));

    /// <summary>Subscript, or text on the baseline, as <see cref="TextStyle.Subscript(bool)"/> describes it.</summary>
    /// <param name="value">True for subscript, false for text on the baseline.</param>
    public TextSpanBuilder Subscript(bool value = true) => Set(Style.Subscript(value));

    /// <summary>Space after each character but the last of a line, as a fraction of the font size.</summary>
    /// <param name="em">The spacing in em. It may be negative.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="em"/> isn't finite.</exception>
    public TextSpanBuilder LetterSpacing(double em) => Set(Style.LetterSpacing(em));

    /// <summary>The line height, as a multiple of the font size.</summary>
    /// <param name="multiple">The multiple, positive and finite.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="multiple"/> isn't positive and finite.</exception>
    public TextSpanBuilder LineHeight(double multiple) => Set(Style.LineHeight(multiple));

    /// <summary>Kerning, on by default, or none, as <see cref="TextStyle.Kerning(bool)"/> describes it.</summary>
    /// <param name="value">True to kern, false for none.</param>
    public TextSpanBuilder Kerning(bool value = true) => Set(Style.Kerning(value));

    /// <summary>Standard ligatures, on by default, or none, as <see cref="TextStyle.Ligatures(bool)"/> describes
    /// them.</summary>
    /// <param name="value">True for ligatures, false for none.</param>
    public TextSpanBuilder Ligatures(bool value = true) => Set(Style.Ligatures(value));

    /// <summary>The span's language, as <see cref="TextStyle.Language(string)"/> describes it.</summary>
    /// <param name="tag">The BCP 47 tag, such as <c>en-GB</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="tag"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="tag"/> isn't a BCP 47 tag by its syntax.</exception>
    public TextSpanBuilder Language(string tag) => Set(Style.Language(tag));

    /// <summary>Hyphenation, or none, as <see cref="TextStyle.Hyphenate(bool)"/> describes it.</summary>
    /// <param name="value">True to hyphenate, false for none.</param>
    public TextSpanBuilder Hyphenate(bool value = true) => Set(Style.Hyphenate(value));

    /// <summary>
    /// Makes the span a link to the section named <paramref name="name"/> (spec LK-02): each line it has text on, from
    /// the line's top to its bottom, jumps to the section's place. A link has no border and doesn't change how the span
    /// draws; colour and underline style it. A later <c>Link</c> or <see cref="Hyperlink"/> replaces it. Saving the
    /// document throws <see cref="LayoutException"/> when the span is drawn and no section of the name is.
    /// </summary>
    /// <param name="name">The section's name, by <see cref="ContainerExtensions.Section"/>'s rule.</param>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> breaks the rule for a section's name.</exception>
    public TextSpanBuilder Link(string name)
    {
        SectionName.Check(name, nameof(name));
        return SetTarget(new SectionTarget(name));
    }

    /// <summary>
    /// Makes the span a link to the web address <paramref name="url"/> (spec LK-02): each line it has text on, from the
    /// line's top to its bottom, opens it. The address is written in ASCII, as
    /// <see cref="ContainerExtensions.Hyperlink"/> writes it. A later <see cref="Link"/> or <c>Hyperlink</c> replaces it.
    /// </summary>
    /// <param name="url">An absolute address with the scheme <c>http</c>, <c>https</c>, <c>mailto</c> or <c>tel</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="url"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="url"/> isn't absolute, or has another scheme.</exception>
    public TextSpanBuilder Hyperlink(string url) => SetTarget(new AddressTarget(LinkAddress.Parse(url, nameof(url))));

    private TextSpanBuilder SetTarget(LinkTarget target)
    {
        _node.ThrowIfBuilt();
        Target = target;
        return this;
    }

    private TextSpanBuilder Set(TextStyle style)
    {
        _node.ThrowIfBuilt();
        Style = style;
        return this;
    }
}
