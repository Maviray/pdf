using Maviray.Pdf.Drawing;

namespace Maviray.Pdf;

/// <summary>
/// Draws on a canvas: shapes and clips, recorded in the order of the calls, so a later shape lies over an earlier one.
/// Coordinates, sizes, stroke widths and dash lengths are in the canvas's unit, from its top-left corner, with y growing
/// downward. Everything is clipped to the canvas's box.
/// </summary>
public sealed class CanvasBuilder
{
    private readonly List<object> _items = [];
    private readonly double _scale;

    internal CanvasBuilder(double width, double height, double scale)
    {
        Width = width;
        Height = height;
        _scale = scale;
    }

    /// <summary>The canvas's width, in its unit.</summary>
    public double Width { get; }

    /// <summary>The canvas's height, in its unit.</summary>
    public double Height { get; }

    /// <summary>A straight line from (<paramref name="x1"/>, <paramref name="y1"/>) to (<paramref name="x2"/>, <paramref name="y2"/>).</summary>
    /// <param name="x1">The start's distance from the left edge.</param>
    /// <param name="y1">The start's distance from the top edge.</param>
    /// <param name="x2">The end's distance from the left edge.</param>
    /// <param name="y2">The end's distance from the top edge.</param>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate isn't a finite number.</exception>
    public CanvasShape Line(double x1, double y1, double x2, double y2) => Add(path => path.MoveTo(x1, y1).LineTo(x2, y2));

    /// <summary>A rectangle, with rounded corners when <paramref name="cornerRadius"/> is above 0, as <see cref="PathBuilder.Rectangle"/> draws it.</summary>
    /// <param name="x">The left edge's distance from the canvas's left edge.</param>
    /// <param name="y">The top edge's distance from the canvas's top edge.</param>
    /// <param name="width">The width, 0 or more.</param>
    /// <param name="height">The height, 0 or more.</param>
    /// <param name="cornerRadius">The corners' radius, 0 or more, cut to half the shorter side.</param>
    /// <exception cref="ArgumentOutOfRangeException">A value isn't a finite number, or a size or the radius is negative.</exception>
    public CanvasShape Rectangle(double x, double y, double width, double height, double cornerRadius = 0) =>
        Add(path => path.Rectangle(x, y, width, height, cornerRadius));

    /// <summary>An ellipse that fills the box.</summary>
    /// <param name="x">The box's left edge, from the canvas's left edge.</param>
    /// <param name="y">The box's top edge, from the canvas's top edge.</param>
    /// <param name="width">The box's width, 0 or more.</param>
    /// <param name="height">The box's height, 0 or more.</param>
    /// <exception cref="ArgumentOutOfRangeException">A value isn't a finite number, or a size is negative.</exception>
    public CanvasShape Ellipse(double x, double y, double width, double height) => Add(path => path.Ellipse(x, y, width, height));

    /// <summary>A shape of any path: lines, curves, arcs and closed subpaths, filled by the nonzero winding rule.</summary>
    /// <param name="path">Builds the path, at the call.</param>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is null.</exception>
    public CanvasShape Path(Action<PathBuilder> path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return Add(path);
    }

    /// <summary>Draws what <paramref name="draw"/> adds clipped to a path, and to every clip around it.</summary>
    /// <param name="path">Builds the clipping path, at the call.</param>
    /// <param name="draw">Draws the clipped shapes, at the call, on a canvas of the same size and unit.</param>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> or <paramref name="draw"/> is null.</exception>
    public void Clip(Action<PathBuilder> path, Action<CanvasBuilder> draw)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(draw);
        var builder = new PathBuilder();
        path(builder);
        var inside = new CanvasBuilder(Width, Height, _scale);
        draw(inside);
        _items.Add(new ClipEntry(builder.Path, inside));
    }

    /// <summary>
    /// The drawing, once the callback has returned. Throws when a shape, those in clips included, is neither filled nor
    /// stroked (P2.21 plan, ruling 3).
    /// </summary>
    internal VectorDrawing Finish()
    {
        var count = 0;
        return new VectorDrawing(Width, Height, _scale, Freeze(ref count));
    }

    private List<VectorItem> Freeze(ref int count)
    {
        var items = new List<VectorItem>(_items.Count);
        foreach (var item in _items)
        {
            if (item is CanvasShape shape)
            {
                count++;
                if (!shape.IsPainted)
                {
                    throw new ArgumentException($"Shape {count} of the canvas is neither filled nor stroked.");
                }

                items.Add(shape.ToItem());
            }
            else
            {
                var clip = (ClipEntry)item;
                items.Add(new VectorClip(clip.Path, clip.Inside.Freeze(ref count)));
            }
        }

        return items;
    }

    private CanvasShape Add(Action<PathBuilder> path)
    {
        var builder = new PathBuilder();
        path(builder);
        var shape = new CanvasShape(builder.Path);
        _items.Add(shape);
        return shape;
    }

    private sealed record ClipEntry(VectorPath Path, CanvasBuilder Inside);
}
