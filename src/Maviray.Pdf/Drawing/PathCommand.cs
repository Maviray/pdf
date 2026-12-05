namespace Maviray.Pdf.Drawing;

/// <summary>
/// One step of a recorded path, in canvas units from the canvas's top-left corner, y downward (spec VG-02). A move or a
/// line uses (X1, Y1); a curve uses all three points; a close uses none.
/// </summary>
internal readonly record struct PathCommand(
    PathCommandKind Kind,
    double X1 = 0,
    double Y1 = 0,
    double X2 = 0,
    double Y2 = 0,
    double X3 = 0,
    double Y3 = 0);
