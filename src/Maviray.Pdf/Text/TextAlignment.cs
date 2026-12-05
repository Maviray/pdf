namespace Maviray.Pdf.Text;

/// <summary>How a paragraph's lines sit in the available width (spec T-10, and TX-02 for justification).</summary>
internal enum TextAlignment
{
    Left,
    Center,
    Right,

    /// <summary>
    /// Lines that end at an allowed break are spread to both edges, their spaces between words sharing the extra width.
    /// The last line, a line that ends at a required break, and a line with no such space are aligned left.
    /// </summary>
    Justify,
}
