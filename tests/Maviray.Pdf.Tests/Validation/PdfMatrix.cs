namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// A matrix a page's content sets with <c>cm</c>, right after a <c>q</c>: its six numbers, as written, and whether the
/// next operator paints an image XObject, <c>/name Do</c>.
/// </summary>
internal sealed record PdfMatrix(double A, double B, double C, double D, double E, double F, bool PaintsImage);
