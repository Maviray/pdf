using System.Globalization;
using Maviray.Pdf.Fonts;
using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Layout;

/// <summary>
/// Where elements report diagnostics during the render pass (spec L-14). Each goes to the handler at most once per
/// document: a missing glyph once per font and code point, a substituted face once per requested family, weight and
/// style, a font's unreadable layout table once per font and table, an image's colour profile that can't be used once
/// per image file, and content that couldn't be kept together once per element, which the element itself sees to
/// (TB-08). Without a handler they are dropped.
/// </summary>
/// <param name="handler">Receives the diagnostics, or null.</param>
/// <param name="refusesMissingGlyphs">Whether a missing glyph is an error instead, as PDF/A asks (E-04).</param>
/// <param name="refusesCmykColors">Whether a CMYK colour that is drawn is an error, as PDF/A asks (CM-03).</param>
internal sealed class DiagnosticSink(Action<Diagnostic>? handler, bool refusesMissingGlyphs = false, bool refusesCmykColors = false)
{
    private readonly HashSet<(TrueTypeFont Font, int CodePoint)> _missing = [];
    private readonly HashSet<(string Family, int Weight, bool Italic)> _substituted = [];
    private readonly HashSet<(TrueTypeFont Font, string Table)> _ignoredTables = [];
    private readonly HashSet<string> _ignoredProfiles = new(StringComparer.Ordinal);

    /// <summary>Whether a character its font doesn't have stops the document, with an error from the element that would
    /// draw it, instead of being reported. <see cref="MissingGlyph"/> drops it then.</summary>
    public bool RefusesMissingGlyphs { get; } = refusesMissingGlyphs;

    /// <summary>Whether a CMYK colour stops the document, with an error from the element that would draw it, or for the page
    /// whose colour it is (<see cref="CmykRefusal"/>).</summary>
    public bool RefusesCmykColors { get; } = refusesCmykColors;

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

    /// <summary>A layout table of <paramref name="font"/> that can't be read, which text that kerns needs (KL-03).</summary>
    public void FontFeaturesIgnored(TrueTypeFont font, string table, string path, int page, string message)
    {
        if (_ignoredTables.Add((font, table)))
        {
            handler?.Invoke(new Diagnostic(DiagnosticKind.FontFeaturesIgnored, message, path, page));
        }
    }

    /// <summary>The colour profile of <paramref name="image"/>'s file that can't be used, if any (IC-05).</summary>
    public void ColorProfileIgnored(RasterImage image, string path, int page)
    {
        if (image.IgnoredProfileReason is { } reason && _ignoredProfiles.Add(image.Digest))
        {
            handler?.Invoke(new Diagnostic(
                DiagnosticKind.ColorProfileIgnored,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The {image.Format} of {image.PixelWidth} × {image.PixelHeight} pixels has a colour profile that is ignored: {reason}."),
                path,
                page));
        }
    }

    public void Substituted(string family, int weight, bool italic, string path, int page, string message)
    {
        if (_substituted.Add((family.ToUpperInvariant(), weight, italic)))
        {
            handler?.Invoke(new Diagnostic(DiagnosticKind.FontFaceSubstituted, message, path, page));
        }
    }
}
