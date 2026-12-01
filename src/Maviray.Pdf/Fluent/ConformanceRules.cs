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

    /// <exception cref="InvalidOperationException">A page side, a text of the metadata or an attachment is one PDF/A
    /// doesn't allow.</exception>
    public static void Check(
        PdfConformance conformance,
        IReadOnlyList<PageSet> sets,
        PdfDocumentInfo info,
        string? language,
        IReadOnlyList<PdfAttachment> attachments)
    {
        ArgumentNullException.ThrowIfNull(sets);
        ArgumentNullException.ThrowIfNull(info);
        ArgumentNullException.ThrowIfNull(attachments);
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
        CheckText("metadata's Title", cleaned.Title);
        CheckText("metadata's Author", cleaned.Author);
        CheckText("metadata's Subject", cleaned.Subject);
        CheckText("metadata's Keywords", cleaned.Keywords);
        CheckText("metadata's Creator", cleaned.Creator);
        CheckText("metadata's Language", language);
        if (conformance == PdfConformance.PdfA2b && attachments.Count > 0)
        {
            // PDF/A-2 allows only attachments that are PDF/A themselves, which the library can't check.
            throw new InvalidOperationException(
                $"PDF/A-2b doesn't allow the attachment '{attachments[0].FileName}'. Make the document PDF/A-3b, or leave the attachment out.");
        }

        foreach (var attachment in attachments)
        {
            CheckText($"description of the attachment '{attachment.FileName}'", attachment.Description);

            // ISO 32000-2 asks for the date of a file that is associated with the document. veraPDF doesn't look at it.
            if ((attachment.ModificationDate ?? info.CreationDate) is null)
            {
                throw new InvalidOperationException(
                    $"PDF/A-3b needs a date for the attachment '{attachment.FileName}'. Set its ModificationDate, or the metadata's CreationDate.");
            }
        }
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

    private static void CheckText(string what, string? text)
    {
        if (text is not null && PdfString.FromText(text).Bytes.Length is var length and > MaxStringBytes)
        {
            throw new InvalidOperationException(string.Create(
                CultureInfo.InvariantCulture,
                $"The {what} is {length} bytes long as a PDF string, and PDF/A allows 32,767."));
        }
    }
}
