using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>An element a Text sets in its lines, and where it stands in its line (spec IE-01).</summary>
internal readonly record struct TextInline(Element Element, InlineAlignment Alignment);
