using System.Text.Json;

namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// A link annotation read back from a PDF (spec LK-04): its page from 1, its <c>/Rect</c>, its <c>URI</c> action's
/// address or its <c>/Dest</c> name, and its whole dictionary as qpdf's JSON gives it.
/// </summary>
internal sealed record PdfLinkAnnotation(int Page, double Left, double Bottom, double Right, double Top, string? Uri, string? Dest, JsonElement Dictionary);
