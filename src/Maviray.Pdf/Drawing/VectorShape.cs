using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Drawing;

/// <summary>
/// A shape of a recorded drawing (spec VG-03): its path, filled before it is stroked. A null colour paints nothing.
/// Opacities run from 0 to 1, and the stroke width and dash lengths are in canvas units.
/// </summary>
internal sealed record VectorShape(
    VectorPath Path,
    DeviceColor? Fill,
    double FillOpacity,
    DeviceColor? Stroke,
    double StrokeWidth,
    double StrokeOpacity,
    IReadOnlyList<double> Dash,
    LineCap Cap,
    LineJoin Join) : VectorItem;
