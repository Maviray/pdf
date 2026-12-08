namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// A bookmark read back from a PDF (spec BK-02): its title, its depth from 0 at the top, and its destination: a page from
/// 1 and an <c>/XYZ</c> top, or a named destination's name, with page and top 0. <c>Count</c> is its <c>/Count</c>, 0 when
/// it has no children.
/// </summary>
internal sealed record PdfOutlineItem(string Title, int Depth, int Page, double Top, string? Dest, int Count);
