namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// One line of <c>pdfimages -list</c>: an image drawn on a page, as poppler finds it in the file, with its resolution
/// where it is drawn, in pixels per inch each way.
/// </summary>
internal sealed record PdfImageReport(
    int Page,
    string Type,
    int Width,
    int Height,
    string Color,
    int Components,
    int BitsPerComponent,
    string Encoding,
    int Object,
    int XPpi,
    int YPpi);
