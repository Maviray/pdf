using Maviray.Pdf.Fonts;
using Maviray.Pdf.Text;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Elements;

/// <summary>
/// A Text element's preparation (spec L-07): the prepared paragraph, each span's colour, the faces that were
/// substituted, and the page number and count it shows, 0 for one it doesn't.
/// </summary>
internal sealed class PreparedText(
    PreparedParagraph paragraph,
    RgbColor[] colors,
    IReadOnlyList<FaceSubstitution> substitutions,
    int number,
    int total)
{
    public PreparedParagraph Paragraph { get; } = paragraph;

    public RgbColor[] Colors { get; } = colors;

    /// <summary>Each family whose face was substituted, with the span and the index in its fonts it stands at (TX-04).</summary>
    public IReadOnlyList<FaceSubstitution> Substitutions { get; } = substitutions;

    public int Number { get; } = number;

    public int Total { get; } = total;
}
