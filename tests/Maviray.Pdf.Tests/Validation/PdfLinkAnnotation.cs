using System.Text.Json;

namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// A link annotation read back from a PDF (spec LK-04): its page from 1, its <c>/Rect</c>, its <c>URI</c> action's
/// address or its <c>/Dest</c> name, and its whole dictionary as qpdf's JSON gives it.
/// </summary>
internal sealed record PdfLinkAnnotation(int Page, double Left, double Bottom, double Right, double Top, string? Uri, string? Dest, JsonElement Dictionary)
{
    /// <summary>
    /// Whether the area covers <paramref name="word"/>, on a page <paramref name="pageHeight"/> points tall: its left and
    /// right edges lie inside within 0.5 pt, and its middle between the area's top and bottom, since poppler's box is the
    /// font's, a little taller or shorter than the line.
    /// </summary>
    public bool Covers(PdfWord word, double pageHeight)
    {
        ArgumentNullException.ThrowIfNull(word);
        var middle = pageHeight - ((word.YMin + word.YMax) / 2);
        return word.XMin >= Left - 0.5 && word.XMax <= Right + 0.5 && middle > Bottom && middle < Top;
    }
}
