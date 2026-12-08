using Maviray.Pdf.Drawing;

namespace Maviray.Pdf.Elements;

/// <summary>A span of a Text element (spec L-07): what it shows, and its own style.</summary>
/// <param name="Kind">Its own text, the page number, the page count, or a section's page.</param>
/// <param name="Text">The text, for <see cref="TextRunKind.Text"/>, or the section's name, for
/// <see cref="TextRunKind.PageNumberOf"/>.</param>
/// <param name="Style">The span's style, over the element's.</param>
/// <param name="Link">Where the span links to, or null (spec LK-02).</param>
internal readonly record struct TextRun(TextRunKind Kind, string Text, TextStyle Style, LinkTarget? Link = null);
