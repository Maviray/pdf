namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// An outline entry's links read back from a PDF (spec BK-02; P3.17 plan, ruling 6): its <c>/Parent</c>, <c>/Prev</c>,
/// <c>/Next</c>, <c>/First</c> and <c>/Last</c>, each given as the title of the item it points at, or <c>Outlines</c> for
/// the outline dictionary, and its <c>/Count</c>. A link or a count the entry lacks is null. The outline dictionary itself
/// is titled <c>Outlines</c>.
/// </summary>
internal sealed record PdfOutlineLinks(string Title, string? Parent, string? Prev, string? Next, string? First, string? Last, int? Count);
