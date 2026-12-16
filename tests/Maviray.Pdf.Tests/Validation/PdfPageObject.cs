namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// One image, path or text object of a page, as PDFium reads it: its kind, <c>image</c>, <c>path</c> or <c>text</c>, and
/// its bounds, in points from the page's bottom left. A path has its fill colour too, as <c>#RRGGBB</c>, and its fill's
/// alpha, 0 to 255; other objects have an empty colour and an alpha of 0.
/// </summary>
internal sealed record PdfPageObject(string Kind, double Left, double Bottom, double Right, double Top, string Fill = "", int FillAlpha = 0);
