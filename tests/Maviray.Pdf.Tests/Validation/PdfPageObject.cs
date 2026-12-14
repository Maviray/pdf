namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// One image or path object of a page, as PDFium reads it: its kind, <c>image</c> or <c>path</c>, and its bounds, in points
/// from the page's bottom left.
/// </summary>
internal sealed record PdfPageObject(string Kind, double Left, double Bottom, double Right, double Top);
