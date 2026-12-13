using Maviray.Pdf.Text;

namespace Maviray.Pdf.Elements;

/// <summary>
/// A span's style with every value set (spec L-08): the span's own, over the Text element's, over the inherited one
/// (the nearest container default over each outer one, over the page's), over <see cref="BuiltIn"/>.
/// </summary>
/// <param name="Family">The font family.</param>
/// <param name="Size">The size in points.</param>
/// <param name="Weight">The weight, from 1 to 1,000.</param>
/// <param name="Italic">Whether it asks for an italic face.</param>
/// <param name="Color">The text's colour.</param>
/// <param name="Underline">Whether it is underlined.</param>
/// <param name="Strikethrough">Whether it is struck through.</param>
/// <param name="LetterSpacing">The letter spacing in em.</param>
/// <param name="LineHeight">The line height as a multiple of the size, or null for the font's normal one.</param>
/// <param name="Fallbacks">The families a character falls back to, in order (TX-04): none for the built-in default.</param>
/// <param name="Kerning">Whether the text is kerned (KL-01): by default since the 0.7.0 gate (RG-01).</param>
/// <param name="Ligatures">Whether the text forms standard ligatures (KL-01): by default since the 0.7.0 gate
/// (RG-01).</param>
/// <param name="Language">The text's language, a BCP 47 tag, or null for the document's (HY-01).</param>
/// <param name="Hyphenate">Whether the text is hyphenated where its language has patterns (HY-01): by default.</param>
/// <param name="Script">Whether the text is a superscript, a subscript or neither (SP-01): neither by default.</param>
/// <param name="UnderlineStyle">The underline's style (SP-03): solid by default.</param>
/// <param name="UnderlineColor">The underline's colour, or null for the text's, the default.</param>
/// <param name="StrikethroughStyle">The strikethrough's style (SP-03): solid by default.</param>
/// <param name="StrikethroughColor">The strikethrough's colour, or null for the text's, the default.</param>
/// <param name="Background">The background colour (SP-02), or null for none, the default.</param>
internal sealed record ResolvedTextStyle(
    string Family,
    double Size,
    int Weight,
    bool Italic,
    Color Color,
    bool Underline,
    bool Strikethrough,
    double LetterSpacing,
    double? LineHeight,
    IReadOnlyList<string> Fallbacks,
    bool Kerning,
    bool Ligatures,
    string? Language,
    bool Hyphenate,
    ScriptPosition Script = ScriptPosition.None,
    TextLineStyle UnderlineStyle = TextLineStyle.Solid,
    Color? UnderlineColor = null,
    TextLineStyle StrikethroughStyle = TextLineStyle.Solid,
    Color? StrikethroughColor = null,
    Color? Background = null)
{
    /// <summary>The built-in default: Noto Sans, 12 pt, weight 400, upright, black, on the baseline (SP-01), with no
    /// background (SP-02) and no decoration, a decoration that a style sets being solid and in the text's colour
    /// (SP-03), no letter spacing, the font's normal line height, kerned and with standard ligatures (RG-01), in the
    /// document's language, and hyphenated where it has patterns (HY-01).</summary>
    public static ResolvedTextStyle BuiltIn { get; } = new("Noto Sans", 12, 400, false, Color.Black, false, false, 0, null, [], true, true, null, true);

    /// <summary>Whether every value is the same, the fallbacks compared name by name rather than as one list object.</summary>
    public bool Equals(ResolvedTextStyle? other) =>
        other is not null
        && string.Equals(Family, other.Family, StringComparison.Ordinal)
        && Size.Equals(other.Size)
        && Weight == other.Weight
        && Italic == other.Italic
        && Color == other.Color
        && Underline == other.Underline
        && Strikethrough == other.Strikethrough
        && LetterSpacing.Equals(other.LetterSpacing)
        && Nullable.Equals(LineHeight, other.LineHeight)
        && Fallbacks.SequenceEqual(other.Fallbacks, StringComparer.Ordinal)
        && Kerning == other.Kerning
        && Ligatures == other.Ligatures
        && string.Equals(Language, other.Language, StringComparison.Ordinal)
        && Hyphenate == other.Hyphenate
        && Script == other.Script
        && UnderlineStyle == other.UnderlineStyle
        && UnderlineColor == other.UnderlineColor
        && StrikethroughStyle == other.StrikethroughStyle
        && StrikethroughColor == other.StrikethroughColor
        && Background == other.Background;

    public override int GetHashCode() =>
        HashCode.Combine(HashCode.Combine(Family, Size, Weight, Italic, Color), HashCode.Combine(Underline, Strikethrough, LetterSpacing, LineHeight), HashCode.Combine(Fallbacks.Count, Kerning, Ligatures, Language, Hyphenate, Script), HashCode.Combine(UnderlineStyle, UnderlineColor, StrikethroughStyle, StrikethroughColor, Background));

    public static ResolvedTextStyle Resolve(TextStyle span, TextStyle element, TextStyle inherited)
    {
        ArgumentNullException.ThrowIfNull(span);
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(inherited);
        var style = span.Over(element).Over(inherited);
        return new(
            style.Family ?? BuiltIn.Family,
            style.Size ?? BuiltIn.Size,
            style.WeightValue ?? BuiltIn.Weight,
            style.IsItalic ?? BuiltIn.Italic,
            style.Color ?? BuiltIn.Color,
            style.IsUnderlined ?? BuiltIn.Underline,
            style.IsStruckThrough ?? BuiltIn.Strikethrough,
            style.LetterSpacingEm ?? BuiltIn.LetterSpacing,
            style.LineHeightMultiple ?? BuiltIn.LineHeight,
            style.Family is null ? BuiltIn.Fallbacks : style.Fallbacks ?? [],
            style.IsKerned ?? BuiltIn.Kerning,
            style.IsLigated ?? BuiltIn.Ligatures,
            style.LanguageTag ?? BuiltIn.Language,
            style.IsHyphenated ?? BuiltIn.Hyphenate,
            style.Script ?? BuiltIn.Script,
            style.UnderlineLook?.Style ?? BuiltIn.UnderlineStyle,
            style.UnderlineLook is { } underline ? underline.Color : BuiltIn.UnderlineColor,
            style.StrikethroughLook?.Style ?? BuiltIn.StrikethroughStyle,
            style.StrikethroughLook is { } strikethrough ? strikethrough.Color : BuiltIn.StrikethroughColor,
            style.HasBackground ? style.Background : BuiltIn.Background);
    }
}
