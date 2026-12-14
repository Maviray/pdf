using Maviray.Pdf.Drawing;
using Maviray.Pdf.Fonts;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Text;

namespace Maviray.Pdf.Elements;

/// <summary>
/// A Text element's preparation (spec L-07): the prepared paragraph, each span's paint (SP-03), the faces that were
/// substituted, the page number and count it shows, 0 for one it doesn't, and the places its <c>PageNumberOf</c> spans
/// were shown from, null for none (TC-02).
/// </summary>
internal sealed class PreparedText(
    PreparedParagraph paragraph,
    SpanPaint[] paints,
    IReadOnlyList<FaceSubstitution> substitutions,
    int number,
    int total,
    NavigationRecorder? known = null)
{
    public PreparedParagraph Paragraph { get; } = paragraph;

    public SpanPaint[] Paints { get; } = paints;

    /// <summary>Each family whose face was substituted, with the span and the index in its fonts it stands at (TX-04).</summary>
    public IReadOnlyList<FaceSubstitution> Substitutions { get; } = substitutions;

    public int Number { get; } = number;

    public int Total { get; } = total;

    public NavigationRecorder? Known { get; } = known;
}
