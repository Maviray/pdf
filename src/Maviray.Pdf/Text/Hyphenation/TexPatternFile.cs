namespace Maviray.Pdf.Text.Hyphenation;

/// <summary>
/// What a hyph-utf8 pattern file holds (spec HY-02): its patterns, such as <c>hy3ph</c>, its exceptions, such as
/// <c>ta-ble</c>, and the fewest letters a hyphen leaves before and after it in typesetting.
/// </summary>
internal sealed record TexPatternFile(IReadOnlyList<string> Patterns, IReadOnlyList<string> Exceptions, int LeftMin, int RightMin);
