using Maviray.Pdf.Drawing;

namespace Maviray.Pdf;

/// <summary>
/// Builds a path for a canvas: subpaths of lines and curves, in the canvas's unit, from its top-left corner, with y
/// growing downward. Rectangles, ellipses and arcs become curves as they are added.
/// </summary>
public sealed class PathBuilder
{
    // A quarter circle's handle length as a share of its radius: 4/3·(√2 − 1).
    internal const double Kappa = 0.5522847498307936;

    private readonly List<PathCommand> _commands = [];
    private (double X, double Y)? _current;
    private (double X, double Y) _subpathStart;

    internal PathBuilder()
    {
    }

    /// <summary>The path built so far.</summary>
    internal VectorPath Path => new([.. _commands]);

    /// <summary>Starts a new subpath at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    /// <param name="x">The point's distance from the left edge.</param>
    /// <param name="y">The point's distance from the top edge.</param>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate isn't a finite number.</exception>
    public PathBuilder MoveTo(double x, double y)
    {
        Finite(x, nameof(x));
        Finite(y, nameof(y));
        Move(x, y);
        return this;
    }

    /// <summary>A straight line from the current point to (<paramref name="x"/>, <paramref name="y"/>).</summary>
    /// <param name="x">The end's distance from the left edge.</param>
    /// <param name="y">The end's distance from the top edge.</param>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate isn't a finite number.</exception>
    /// <exception cref="InvalidOperationException">No <see cref="MoveTo"/> came first.</exception>
    public PathBuilder LineTo(double x, double y)
    {
        Finite(x, nameof(x));
        Finite(y, nameof(y));
        RequireCurrentPoint(nameof(LineTo));
        Line(x, y);
        return this;
    }

    /// <summary>A cubic Bézier curve from the current point to (<paramref name="x"/>, <paramref name="y"/>).</summary>
    /// <param name="x1">The first handle's distance from the left edge.</param>
    /// <param name="y1">The first handle's distance from the top edge.</param>
    /// <param name="x2">The second handle's distance from the left edge.</param>
    /// <param name="y2">The second handle's distance from the top edge.</param>
    /// <param name="x">The end's distance from the left edge.</param>
    /// <param name="y">The end's distance from the top edge.</param>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate isn't a finite number.</exception>
    /// <exception cref="InvalidOperationException">No <see cref="MoveTo"/> came first.</exception>
    public PathBuilder CurveTo(double x1, double y1, double x2, double y2, double x, double y)
    {
        Finite(x1, nameof(x1));
        Finite(y1, nameof(y1));
        Finite(x2, nameof(x2));
        Finite(y2, nameof(y2));
        Finite(x, nameof(x));
        Finite(y, nameof(y));
        RequireCurrentPoint(nameof(CurveTo));
        Curve(x1, y1, x2, y2, x, y);
        return this;
    }

    /// <summary>
    /// An elliptical arc around (<paramref name="centerX"/>, <paramref name="centerY"/>). It starts with a straight line
    /// from the current point to its start, or a new subpath if there is no current point. Angles are in degrees, clockwise
    /// as seen on the page from the positive x axis; a negative sweep runs counter-clockwise, and a sweep beyond a full
    /// turn is cut to one.
    /// </summary>
    /// <param name="centerX">The centre's distance from the left edge.</param>
    /// <param name="centerY">The centre's distance from the top edge.</param>
    /// <param name="radiusX">The horizontal radius, 0 or more.</param>
    /// <param name="radiusY">The vertical radius, 0 or more.</param>
    /// <param name="startAngle">Where the arc starts, in degrees.</param>
    /// <param name="sweepAngle">How far it turns, in degrees.</param>
    /// <exception cref="ArgumentOutOfRangeException">A value isn't a finite number, or a radius is negative.</exception>
    public PathBuilder Arc(double centerX, double centerY, double radiusX, double radiusY, double startAngle, double sweepAngle)
    {
        Finite(centerX, nameof(centerX));
        Finite(centerY, nameof(centerY));
        NotNegative(radiusX, nameof(radiusX));
        NotNegative(radiusY, nameof(radiusY));
        Finite(startAngle, nameof(startAngle));
        Finite(sweepAngle, nameof(sweepAngle));

        var sweep = Math.Clamp(sweepAngle, -360, 360) * Math.PI / 180;
        var start = startAngle * Math.PI / 180;
        var (startX, startY) = (centerX + (radiusX * Math.Cos(start)), centerY + (radiusY * Math.Sin(start)));
        if (_current is null)
        {
            Move(startX, startY);
        }
        else
        {
            Line(startX, startY);
        }

        if (sweep == 0)
        {
            return this;
        }

        var segments = (int)Math.Ceiling(Math.Abs(sweep) / (Math.PI / 2) - 1e-12);
        var step = sweep / segments;
        var handle = 4.0 / 3 * Math.Tan(step / 4);
        for (var i = 0; i < segments; i++)
        {
            var from = start + (i * step);
            var to = from + step;
            var (cos0, sin0, cos1, sin1) = (Math.Cos(from), Math.Sin(from), Math.Cos(to), Math.Sin(to));
            Curve(
                centerX + (radiusX * (cos0 - (handle * sin0))),
                centerY + (radiusY * (sin0 + (handle * cos0))),
                centerX + (radiusX * (cos1 + (handle * sin1))),
                centerY + (radiusY * (sin1 - (handle * cos1))),
                centerX + (radiusX * cos1),
                centerY + (radiusY * sin1));
        }

        return this;
    }

    /// <summary>
    /// A closed rectangle, clockwise from its top-left corner. With a corner radius, each corner is a quarter of a circle
    /// whose radius is cut to half the shorter side.
    /// </summary>
    /// <param name="x">The left edge's distance from the canvas's left edge.</param>
    /// <param name="y">The top edge's distance from the canvas's top edge.</param>
    /// <param name="width">The width, 0 or more.</param>
    /// <param name="height">The height, 0 or more.</param>
    /// <param name="cornerRadius">The corners' radius, 0 or more; 0 for square corners.</param>
    /// <exception cref="ArgumentOutOfRangeException">A value isn't a finite number, or a size or the radius is negative.</exception>
    public PathBuilder Rectangle(double x, double y, double width, double height, double cornerRadius = 0)
    {
        Finite(x, nameof(x));
        Finite(y, nameof(y));
        NotNegative(width, nameof(width));
        NotNegative(height, nameof(height));
        NotNegative(cornerRadius, nameof(cornerRadius));

        var r = Math.Min(cornerRadius, Math.Min(width, height) / 2);
        var k = Kappa * r;
        var (right, bottom) = (x + width, y + height);
        Move(x + r, y);
        Line(right - r, y);
        if (r > 0)
        {
            Curve(right - r + k, y, right, y + r - k, right, y + r);
        }

        Line(right, bottom - r);
        if (r > 0)
        {
            Curve(right, bottom - r + k, right - r + k, bottom, right - r, bottom);
        }

        Line(x + r, bottom);
        if (r > 0)
        {
            Curve(x + r - k, bottom, x, bottom - r + k, x, bottom - r);
            Line(x, y + r);
            Curve(x, y + r - k, x + r - k, y, x + r, y);
        }

        CloseSubpath();
        return this;
    }

    /// <summary>A closed ellipse that fills the box, clockwise from the middle of its right side.</summary>
    /// <param name="x">The box's left edge, from the canvas's left edge.</param>
    /// <param name="y">The box's top edge, from the canvas's top edge.</param>
    /// <param name="width">The box's width, 0 or more.</param>
    /// <param name="height">The box's height, 0 or more.</param>
    /// <exception cref="ArgumentOutOfRangeException">A value isn't a finite number, or a size is negative.</exception>
    public PathBuilder Ellipse(double x, double y, double width, double height)
    {
        Finite(x, nameof(x));
        Finite(y, nameof(y));
        NotNegative(width, nameof(width));
        NotNegative(height, nameof(height));

        var (rx, ry) = (width / 2, height / 2);
        var (cx, cy) = (x + rx, y + ry);
        var (kx, ky) = (Kappa * rx, Kappa * ry);
        Move(cx + rx, cy);
        Curve(cx + rx, cy + ky, cx + kx, cy + ry, cx, cy + ry);
        Curve(cx - kx, cy + ry, cx - rx, cy + ky, cx - rx, cy);
        Curve(cx - rx, cy - ky, cx - kx, cy - ry, cx, cy - ry);
        Curve(cx + kx, cy - ry, cx + rx, cy - ky, cx + rx, cy);
        CloseSubpath();
        return this;
    }

    /// <summary>Closes the subpath with a straight line back to its start, which becomes the current point.</summary>
    /// <exception cref="InvalidOperationException">No <see cref="MoveTo"/> came first.</exception>
    public PathBuilder Close()
    {
        RequireCurrentPoint(nameof(Close));
        CloseSubpath();
        return this;
    }

    private void Move(double x, double y)
    {
        _commands.Add(new PathCommand(PathCommandKind.MoveTo, x, y));
        _current = _subpathStart = (x, y);
    }

    private void Line(double x, double y)
    {
        _commands.Add(new PathCommand(PathCommandKind.LineTo, x, y));
        _current = (x, y);
    }

    private void Curve(double x1, double y1, double x2, double y2, double x, double y)
    {
        _commands.Add(new PathCommand(PathCommandKind.CurveTo, x1, y1, x2, y2, x, y));
        _current = (x, y);
    }

    private void CloseSubpath()
    {
        _commands.Add(new PathCommand(PathCommandKind.Close));
        _current = _subpathStart;
    }

    private void RequireCurrentPoint(string call)
    {
        if (_current is null)
        {
            throw new InvalidOperationException($"{call} needs a current point: start the path with MoveTo.");
        }
    }

    private static void Finite(double value, string name)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(name, value, "The value must be a finite number.");
        }
    }

    private static void NotNegative(double value, string name)
    {
        if (!double.IsFinite(value) || value < 0)
        {
            throw new ArgumentOutOfRangeException(name, value, "The value must be zero or more, and finite.");
        }
    }
}
