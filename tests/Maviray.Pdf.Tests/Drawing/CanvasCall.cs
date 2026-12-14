using Maviray.Pdf.Drawing;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Text;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Drawing;

/// <summary>
/// One drawing call the recording canvas saw, at its absolute position on the page: a <c>Rectangle</c> with its size and
/// colour, a <c>TextLine</c> with its layout, line, span paints and range of runs, an <c>Image</c> with its box as seen, or a
/// <c>Destination</c> with its name, a <c>Link</c> with its area and target, or a <c>Heading</c> with its title as its
/// name, its level and its section.
/// </summary>
internal sealed record CanvasCall(
    string Kind,
    double X,
    double Y,
    double Width = 0,
    double Height = 0,
    RgbColor? Color = null,
    TextLayout? Layout = null,
    int LineIndex = -1,
    IReadOnlyList<SpanPaint>? Paints = null,
    RasterImage? Image = null,
    VectorDrawing? Drawing = null,
    string? Name = null,
    LinkTarget? Target = null,
    int Level = 0,
    string? Section = null,
    int FirstRun = 0,
    int EndRun = int.MaxValue);
