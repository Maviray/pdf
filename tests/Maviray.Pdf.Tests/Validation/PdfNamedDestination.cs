namespace Maviray.Pdf.Tests.Validation;

/// <summary>A named destination read back from a PDF (spec LK-04): its name, its page from 1, and its <c>/XYZ</c> top.</summary>
internal sealed record PdfNamedDestination(string Name, int Page, double Top);
