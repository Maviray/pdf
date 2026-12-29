using System.Globalization;
using Maviray.Pdf.Fonts;
using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Layout;

/// <summary>
/// Where elements report diagnostics during the render pass (spec L-14). Each goes to the handler at most once per
/// document: a missing glyph once per font and code point, a substituted face once per requested family, weight and
/// style, a font's unreadable layout table once per font and table, an image's colour profile that can't be used once
/// per image file, the pages of a file that <c>Image</c> leaves out once per file, and content that couldn't be kept
/// together once per element, which the element itself sees to (TB-08). An image that can't be scaled down is reported when
/// the document closes, once per file (P4 image downsampling spec, DS-07). Without a handler they are dropped.
/// </summary>
/// <param name="handler">Receives the diagnostics, or null.</param>
/// <param name="refusesMissingGlyphs">Whether a missing glyph is an error instead, as PDF/A asks (E-04).</param>
/// <param name="refusesCmykColors">Whether a CMYK colour that is drawn is an error, as PDF/A asks (CM-03).</param>
/// <param name="keepsImagePlaces">Whether to keep where each image file is first drawn, for
/// <see cref="ImageNotDownsampled"/>.</param>
internal sealed class DiagnosticSink(
    Action<Diagnostic>? handler,
    bool refusesMissingGlyphs = false,
    bool refusesCmykColors = false,
    bool keepsImagePlaces = false)
{
    private readonly HashSet<(TrueTypeFont Font, int CodePoint)> _missing = [];
    private readonly HashSet<(string Family, int Weight, bool Italic)> _substituted = [];
    private readonly HashSet<(TrueTypeFont Font, string Table)> _ignoredTables = [];
    private readonly HashSet<string> _ignoredProfiles = new(StringComparer.Ordinal);
    private readonly HashSet<string> _filesLeftOut = new(StringComparer.Ordinal);

    // Where each image file is first drawn, by its digest, or null where nobody will ask.
    private readonly Dictionary<string, (string Path, int Page)>? _imagePlaces =
        keepsImagePlaces && handler is not null ? new(StringComparer.Ordinal) : null;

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

    /// <summary>The pages of <paramref name="image"/>'s file that aren't drawn, if any (TF-01).</summary>
    public void ImagePagesLeftOut(RasterImage image, string path, int page)
    {
        if (image.PagesLeftOut > 0 && _filesLeftOut.Add(image.FileDigest))
        {
            handler?.Invoke(new Diagnostic(
                DiagnosticKind.ImagePagesLeftOut,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Only the first of the {image.Format}'s {image.PagesLeftOut + 1} pages is drawn, and {image.PagesLeftOut} {(image.PagesLeftOut == 1 ? "is" : "are")} left out. Tiff draws any page of a file."),
                path,
                page));
        }
    }

    /// <summary>
    /// <paramref name="element"/> draws <paramref name="image"/>. A file's first draw is kept, and its path is built only
    /// then (P4.8 plan, ruling 8).
    /// </summary>
    public void ImageDrawn(RasterImage image, Element element, int page)
    {
        if (_imagePlaces is not null && !_imagePlaces.ContainsKey(image.Digest))
        {
            _imagePlaces.Add(image.Digest, ($"Page {page} > {element.Path}", page));
        }
    }

    /// <summary>An image that should be scaled down, and is written as it is for <paramref name="reason"/> (DS-07). It
    /// is reported where <see cref="ImageDrawn"/> first saw its file.</summary>
    public void ImageNotDownsampled(RasterImage image, string reason)
    {
        if (_imagePlaces is not null)
        {
            var (path, page) = _imagePlaces[image.Digest];
            handler?.Invoke(new Diagnostic(
                DiagnosticKind.ImageNotDownsampled,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The {image.Format} of {image.PixelWidth} × {image.PixelHeight} pixels is written as it is, not downsampled: {reason}."),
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
