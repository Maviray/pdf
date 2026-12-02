namespace Maviray.Pdf.Tests.Validation;

/// <summary>One word as <c>pdftotext -bbox</c> reports it: its text and its box, in points from the page's top left.</summary>
internal sealed record PdfWord(string Text, double XMin, double YMin, double XMax, double YMax);
