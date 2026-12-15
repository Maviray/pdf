using Maviray.Pdf.Fluent;

namespace Maviray.Pdf.Drawing;

/// <summary>
/// A box with rounded corners as a path, in points, y downward, and the ring between two such boxes (spec DC-01; P3.19
/// plan, ruling 2). Each round corner is one cubic whose handles lie Kappa times its radii from its ends, as
/// <see cref="PathBuilder"/>'s rectangles have them, and a sharp corner adds no curve.
/// </summary>
internal static class RoundedBox
{
    /// <summary>
    /// One closed subpath, clockwise on the page, in <see cref="PathBuilder.Rectangle"/>'s order: from the end of the
    /// top-left corner along the top edge, then the top-right corner, and so on round.
    /// </summary>
    public static VectorPath Path(double x, double y, double width, double height, CornerRadii radii)
    {
        var commands = new List<PathCommand>(10);
        Clockwise(commands, x, y, width, height, radii);
        return new VectorPath(commands);
    }

    /// <summary>
    /// <see cref="Path"/>'s subpath, then the inner box's, through the same points in reverse order, so under the nonzero
    /// rule the inner box stays empty. An inner box of no width or no height adds nothing.
    /// </summary>
    public static VectorPath Ring(
        double x,
        double y,
        double width,
        double height,
        CornerRadii radii,
        double innerX,
        double innerY,
        double innerWidth,
        double innerHeight,
        CornerRadii innerRadii)
    {
        var commands = new List<PathCommand>(20);
        Clockwise(commands, x, y, width, height, radii);
        if (innerWidth > 0 && innerHeight > 0)
        {
            CounterClockwise(commands, innerX, innerY, innerWidth, innerHeight, innerRadii);
        }

        return new VectorPath(commands);
    }

    private static void Clockwise(List<PathCommand> commands, double x, double y, double w, double h, CornerRadii radii)
    {
        const double k = PathBuilder.Kappa;
        var (tl, tr, br, bl) = (Corner(radii.TopLeft), Corner(radii.TopRight), Corner(radii.BottomRight), Corner(radii.BottomLeft));
        commands.Add(new(PathCommandKind.MoveTo, x + tl.X, y));
        commands.Add(new(PathCommandKind.LineTo, x + w - tr.X, y));
        if (IsRound(tr))
        {
            commands.Add(new(PathCommandKind.CurveTo, x + w - tr.X + (k * tr.X), y, x + w, y + tr.Y - (k * tr.Y), x + w, y + tr.Y));
        }

        commands.Add(new(PathCommandKind.LineTo, x + w, y + h - br.Y));
        if (IsRound(br))
        {
            commands.Add(new(PathCommandKind.CurveTo, x + w, y + h - br.Y + (k * br.Y), x + w - br.X + (k * br.X), y + h, x + w - br.X, y + h));
        }

        commands.Add(new(PathCommandKind.LineTo, x + bl.X, y + h));
        if (IsRound(bl))
        {
            commands.Add(new(PathCommandKind.CurveTo, x + bl.X - (k * bl.X), y + h, x, y + h - bl.Y + (k * bl.Y), x, y + h - bl.Y));
        }

        commands.Add(new(PathCommandKind.LineTo, x, y + tl.Y));
        if (IsRound(tl))
        {
            commands.Add(new(PathCommandKind.CurveTo, x, y + tl.Y - (k * tl.Y), x + tl.X - (k * tl.X), y, x + tl.X, y));
        }

        commands.Add(new(PathCommandKind.Close));
    }

    private static void CounterClockwise(List<PathCommand> commands, double x, double y, double w, double h, CornerRadii radii)
    {
        const double k = PathBuilder.Kappa;
        var (tl, tr, br, bl) = (Corner(radii.TopLeft), Corner(radii.TopRight), Corner(radii.BottomRight), Corner(radii.BottomLeft));
        commands.Add(new(PathCommandKind.MoveTo, x + tl.X, y));
        if (IsRound(tl))
        {
            commands.Add(new(PathCommandKind.CurveTo, x + tl.X - (k * tl.X), y, x, y + tl.Y - (k * tl.Y), x, y + tl.Y));
        }

        commands.Add(new(PathCommandKind.LineTo, x, y + h - bl.Y));
        if (IsRound(bl))
        {
            commands.Add(new(PathCommandKind.CurveTo, x, y + h - bl.Y + (k * bl.Y), x + bl.X - (k * bl.X), y + h, x + bl.X, y + h));
        }

        commands.Add(new(PathCommandKind.LineTo, x + w - br.X, y + h));
        if (IsRound(br))
        {
            commands.Add(new(PathCommandKind.CurveTo, x + w - br.X + (k * br.X), y + h, x + w, y + h - br.Y + (k * br.Y), x + w, y + h - br.Y));
        }

        commands.Add(new(PathCommandKind.LineTo, x + w, y + tr.Y));
        if (IsRound(tr))
        {
            commands.Add(new(PathCommandKind.CurveTo, x + w, y + tr.Y - (k * tr.Y), x + w - tr.X + (k * tr.X), y, x + w - tr.X, y));
        }

        commands.Add(new(PathCommandKind.Close));
    }

    // A sharp corner counts as 0 both ways.
    private static (double X, double Y) Corner((double X, double Y) corner) => CornerRadii.IsSharp(corner) ? (0, 0) : corner;

    private static bool IsRound((double X, double Y) corner) => corner.X > 0;
}
