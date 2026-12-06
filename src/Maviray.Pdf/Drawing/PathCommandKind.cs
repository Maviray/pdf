namespace Maviray.Pdf.Drawing;

/// <summary>What a <see cref="PathCommand"/> adds to a path (spec VG-02; P2.21 plan, ruling 1).</summary>
internal enum PathCommandKind
{
    /// <summary>Starts a subpath at (X1, Y1).</summary>
    MoveTo,

    /// <summary>A straight line to (X1, Y1).</summary>
    LineTo,

    /// <summary>A cubic Bézier curve with handles (X1, Y1) and (X2, Y2), to (X3, Y3).</summary>
    CurveTo,

    /// <summary>Closes the subpath with a straight line to its start.</summary>
    Close,
}
