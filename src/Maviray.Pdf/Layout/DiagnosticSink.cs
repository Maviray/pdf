using Maviray.Pdf.Fonts;

namespace Maviray.Pdf.Layout;

/// <summary>
/// Where elements report diagnostics during the render pass (spec L-14). Each goes to the handler at most once per
/// document: a missing glyph once per font and code point, a substituted face once per requested family, weight and
/// style, and content that couldn't be kept together once per element, which the element itself sees to (TB-08). Without
/// a handler they are dropped.
/// </summary>
/// <param name="handler">Receives the diagnostics, or null.</param>
/// <param name="refusesMissingGlyphs">Whether a missing glyph is an error instead, as PDF/A asks (E-04).</param>
internal sealed class DiagnosticSink(Action<Diagnostic>? handler, bool refusesMissingGlyphs = false)
{
    private readonly HashSet<(TrueTypeFont Font, int CodePoint)> _missing = [];
    private readonly HashSet<(string Family, int Weight, bool Italic)> _substituted = [];

    /// <summary>Whether a character its font doesn't have stops the document, with an error from the element that would
    /// draw it, instead of being reported. <see cref="MissingGlyph"/> drops it then.</summary>
    public bool RefusesMissingGlyphs { get; } = refusesMissingGlyphs;

    public void MissingGlyph(TrueTypeFont font, int codePoint, string path, int page, string message)
    {
        if (!RefusesMissingGlyphs && _missing.Add((font, codePoint)))
        {
            handler?.Invoke(new Diagnostic(DiagnosticKind.MissingGlyph, message, path, page));
        }
    }

    /// <summary>A <c>KeepTogether</c> or <c>RequireSpace</c> whose content splits on a page with keep-together relaxed.</summary>
    public void KeepTogetherBroken(string path, int page, string message) =>
        handler?.Invoke(new Diagnostic(DiagnosticKind.KeepTogetherBroken, message, path, page));

    public void Substituted(string family, int weight, bool italic, string path, int page, string message)
    {
        if (_substituted.Add((family.ToUpperInvariant(), weight, italic)))
        {
            handler?.Invoke(new Diagnostic(DiagnosticKind.FontFaceSubstituted, message, path, page));
        }
    }
}
