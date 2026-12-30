using System.Globalization;
using Maviray.Pdf.Imaging;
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

    /// <summary>The conformance of the file: the one that is set, or PDF/A-3b for an e-invoice without one (spec E-06).</summary>
    /// <exception cref="InvalidOperationException">An e-invoice is set to PDF/A-2b.</exception>
    public static PdfConformance Resolve(PdfConformance conformance, FacturXProfile? invoice)
    {
        if (invoice is null)
        {
            return conformance;
        }

        return conformance != PdfConformance.PdfA2b
            ? PdfConformance.PdfA3b
            : throw new InvalidOperationException(
                "An e-invoice is PDF/A-3b, and the document's conformance is PDF/A-2b. Leave it unset, or set PdfConformance.PdfA3b.");
    }

    /// <exception cref="InvalidOperationException">A page side, a text of the metadata, an attachment or an image is one
    /// PDF/A doesn't allow.</exception>
    public static void Check(
        PdfConformance conformance,
        IReadOnlyList<PageSet> sets,
        PdfDocumentInfo info,
        string? language,
        IReadOnlyList<PdfAttachment> attachments,
        FacturXProfile? invoice,
        IReadOnlyList<RasterImage> images)
    {
        ArgumentNullException.ThrowIfNull(sets);
        ArgumentNullException.ThrowIfNull(info);
        ArgumentNullException.ThrowIfNull(attachments);
        ArgumentNullException.ThrowIfNull(images);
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
                // An e-invoice is the first attachment, and has no date of its own to set.
                throw new InvalidOperationException(
                    invoice is not null && ReferenceEquals(attachment, attachments[0])
                        ? "PDF/A-3b needs a date for the e-invoice. Set the metadata's CreationDate."
                        : $"PDF/A-3b needs a date for the attachment '{attachment.FileName}'. Set its ModificationDate, or the metadata's CreationDate.");
            }
        }

        // PDF/A's device colours must match its sRGB OutputIntent (spec IM-08), so a CMYK image needs a profile of
        // its own (IC-04). One it carries that is ignored is named, with why (P4.2 review, minor 2).
        foreach (var image in images)
        {
            if (image.IsCmyk && image.Profile is null)
            {
                var ignored = image.IgnoredProfileReason is { } reason
                    ? $" The colour profile it carries is ignored: {reason}."
                    : "";
                throw new InvalidOperationException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"{(conformance == PdfConformance.PdfA2b ? "PDF/A-2b" : "PDF/A-3b")} doesn't allow the CMYK {image.Format} of {image.PixelWidth} × {image.PixelHeight} pixels: it has no usable colour profile, and PDF/A needs its colours to match the document's sRGB profile or a profile of their own.{ignored} Convert the image to RGB, give it a colour profile, or leave the conformance unset."));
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
