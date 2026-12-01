using System.Globalization;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf;

/// <summary>
/// What a conformance refuses before anything is written (spec E-04, E-08). A character its font doesn't have is found
/// later, where the render pass draws it.
/// </summary>
internal static class ConformanceRules
{
    private const double MinSide = 3;
    private const double MaxSide = 14_400;
    private const int MaxStringBytes = 32_767;

    /// <exception cref="InvalidOperationException">A page side or a text of the metadata is one PDF/A doesn't allow.</exception>
    public static void Check(PdfConformance conformance, IReadOnlyList<PageSet> sets, PdfDocumentInfo info, string? language)
    {
        ArgumentNullException.ThrowIfNull(sets);
        ArgumentNullException.ThrowIfNull(info);
        if (conformance == PdfConformance.None)
        {
            return;
        }

        for (var i = 0; i < sets.Count; i++)
        {
            CheckSide(i + 1, sets[i].Width, "wide");
            CheckSide(i + 1, sets[i].Height, "high");
        }

        var cleaned = info.Cleaned();
        CheckText("Title", cleaned.Title);
        CheckText("Author", cleaned.Author);
        CheckText("Subject", cleaned.Subject);
        CheckText("Keywords", cleaned.Keywords);
        CheckText("Creator", cleaned.Creator);
        CheckText("Language", language);
    }

    // The side as it was given: 2.99999 would be written as 3, and the message must still say what is wrong with it.
    private static void CheckSide(int set, double points, string direction)
    {
        if (points is < MinSide or > MaxSide)
        {
            throw new InvalidOperationException(string.Create(
                CultureInfo.InvariantCulture,
                $"Page set {set} is {points:R} points {direction}, and PDF/A allows 3 to 14,400."));
        }
    }

    private static void CheckText(string property, string? text)
    {
        if (text is not null && PdfString.FromText(text).Bytes.Length is var length and > MaxStringBytes)
        {
            throw new InvalidOperationException(string.Create(
                CultureInfo.InvariantCulture,
                $"The metadata's {property} is {length} bytes long as a PDF string, and PDF/A allows 32,767."));
        }
    }
}
