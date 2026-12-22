using Maviray.Pdf.Drawing;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf;

/// <summary>
/// A shape on a canvas, and how it is painted: filled, stroked, or both, the fill first. A shape neither filled nor
/// stroked is an error once the canvas's callback returns. Calling a method again replaces what the first call set.
/// </summary>
public sealed class CanvasShape
{
    private readonly VectorPath _path;
    private DeviceColor? _fill;
    private double _fillOpacity = 1;
    private DeviceColor? _stroke;
    private double _strokeWidth = 1;
    private double _strokeOpacity = 1;
    private double[] _dash = [];
    private LineCap _cap = LineCap.Butt;
    private LineJoin _join = LineJoin.Miter;

    internal CanvasShape(VectorPath path) => _path = path;

    /// <summary>Whether it is filled or stroked.</summary>
    internal bool IsPainted => _fill is not null || _stroke is not null;

    /// <summary>Fills the shape's inside, by the nonzero winding rule.</summary>
    /// <param name="color">The fill's colour.</param>
    /// <param name="opacity">From 0, invisible, to 1, opaque.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="opacity"/> isn't from 0 to 1.</exception>
    public CanvasShape Fill(Color color, double opacity = 1)
    {
        Opacity(opacity, nameof(opacity));
        _fill = color.ToDevice();
        _fillOpacity = opacity;
        return this;
    }

    /// <summary>Strokes the shape's outline, centred on its path.</summary>
    /// <param name="color">The stroke's colour.</param>
    /// <param name="width">The stroke's width in the canvas's unit, greater than 0.</param>
    /// <param name="opacity">From 0, invisible, to 1, opaque.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="width"/> isn't positive and finite, or
    /// <paramref name="opacity"/> isn't from 0 to 1.</exception>
    public CanvasShape Stroke(Color color, double width = 1, double opacity = 1)
    {
        if (!double.IsFinite(width) || width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), width, "A stroke's width must be positive and finite.");
        }

        Opacity(opacity, nameof(opacity));
        _stroke = color.ToDevice();
        _strokeWidth = width;
        _strokeOpacity = opacity;
        return this;
    }

    /// <summary>
    /// Dashes the stroke: the lengths, in the canvas's unit, alternate between drawn and left out, from the start of each
    /// subpath.
    /// </summary>
    /// <param name="pattern">One length or more, each 0 or more and finite, not all 0.</param>
    /// <exception cref="ArgumentNullException"><paramref name="pattern"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="pattern"/> is empty, all zeros, or holds a length that is
    /// negative or not finite.</exception>
    public CanvasShape Dash(params double[] pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        if (pattern.Length == 0)
        {
            throw new ArgumentException("A dash pattern needs one length or more.", nameof(pattern));
        }

        foreach (var length in pattern)
        {
            if (!double.IsFinite(length) || length < 0)
            {
                throw new ArgumentException("A dash length must be zero or more, and finite.", nameof(pattern));
            }
        }

        if (pattern.All(length => length == 0))
        {
            throw new ArgumentException("A dash pattern can't be all zeros.", nameof(pattern));
        }

        _dash = [.. pattern];
        return this;
    }

    /// <summary>How the stroke ends: <see cref="LineCap.Butt"/> unless set.</summary>
    /// <param name="cap">The cap.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="cap"/> isn't a defined value.</exception>
    public CanvasShape Cap(LineCap cap)
    {
        if (!Enum.IsDefined(cap))
        {
            throw new ArgumentOutOfRangeException(nameof(cap), cap, "The cap isn't a defined value.");
        }

        _cap = cap;
        return this;
    }

    /// <summary>How the stroke turns corners: <see cref="LineJoin.Miter"/> unless set.</summary>
    /// <param name="join">The join.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="join"/> isn't a defined value.</exception>
    public CanvasShape Join(LineJoin join)
    {
        if (!Enum.IsDefined(join))
        {
            throw new ArgumentOutOfRangeException(nameof(join), join, "The join isn't a defined value.");
        }

        _join = join;
        return this;
    }

    /// <summary>The shape as recorded.</summary>
    internal VectorShape ToItem() => new(_path, _fill, _fillOpacity, _stroke, _strokeWidth, _strokeOpacity, _dash, _cap, _join);

    private static void Opacity(double opacity, string name)
    {
        if (!(opacity >= 0 && opacity <= 1))
        {
            throw new ArgumentOutOfRangeException(name, opacity, "An opacity runs from 0 to 1.");
        }
    }
}
