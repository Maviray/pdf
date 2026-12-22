using Maviray.Pdf.Drawing;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Text;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Drawing;

/// <summary>
/// One drawing call the recording canvas saw, at its absolute position on the page: a <c>Rectangle</c> with its size and
/// colour, a <c>TextLine</c> with its layout, line, span paints and range of runs, an <c>Image</c> with its box as seen, or a
/// <c>Destination</c> with its name and its top edge's width, a <c>Link</c> with its area, target and transform, a
/// <c>Heading</c> with its title as its name, its level, its section, its top edge's width and its transform, a
/// <c>Transform</c> with its transform at the offset, and the <c>EndTransform</c> that pops it, or a <c>Path</c> with its
/// path and colour, or a <c>Clip</c> with its path, at the offset, and the <c>EndClip</c> that pops it, or a <c>Shadow</c>
/// with its shape, colour and opacity, at the offset. A path compares its commands by reference, so tests compare
/// <c>Path.Commands</c> as sequences.
/// </summary>
internal sealed record CanvasCall(
    string Kind,
    double X,
    double Y,
    double Width = 0,
    double Height = 0,
    DeviceColor? Color = null,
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
    int EndRun = int.MaxValue,
    Transform? Transform = null,
    VectorPath? Path = null,
    ShadowShape? Shadow = null,
    double Opacity = 1);
