namespace Maviray.Pdf.Text;

/// <summary>
/// How a text's paragraphs are set (spec PA-01, PA-02): the space below each paragraph but the last, the first line's
/// indent, and the most lines the text draws. A text that sets none of them has none, so it fills as before (RG-01;
/// P3.14 plan, ruling 1).
/// </summary>
/// <param name="Spacing">The space in points below each line that ends a paragraph, but the text's last.</param>
/// <param name="Indent">How far in points each paragraph's first line starts to the right, in left-aligned and justified text.</param>
/// <param name="MaxLines">The most lines the text draws, over all its pages.</param>
internal sealed record ParagraphFormat(double Spacing = 0, double Indent = 0, int MaxLines = int.MaxValue);
