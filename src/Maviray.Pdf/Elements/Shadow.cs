using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Elements;

/// <summary>
/// A shadow under a child (spec DC-02; P3.19 plan, ruling 8). It measures as its child, and takes no space. On every page
/// part it draws its shape, then the child: the box it is drawn in, rounded as the <c>CornerRadius</c> directly inside
/// rounds it, moved by the offsets, and grown by the spread on every side, with its radius alike. A sharp box stays
/// sharp. A shape of no width or height, or a shadow of no opacity, draws nothing. Without stretching, the box is its
/// child's height, as a <c>Border</c>'s or <c>Background</c>'s is (P3.19 review).
/// </summary>
internal sealed class Shadow : Element
{
    private readonly DeviceColor _color;
    private readonly double _blur;
    private readonly double _offsetX;
    private readonly double _offsetY;
    private readonly double _spread;
    private readonly double _opacity;
    private readonly double _radius;
    private readonly Element _child;
    private readonly bool _stretch;

    /// <param name="color">The shadow's colour.</param>
    /// <param name="blur">CSS's blur in points, zero or more.</param>
    /// <param name="offsetX">How far right the shape is moved, in points.</param>
    /// <param name="offsetY">How far down the shape is moved, in points.</param>
    /// <param name="spread">How far the shape grows on every side, in points; negative shrinks it.</param>
    /// <param name="opacity">The opacity, from 0 to 1.</param>
    /// <param name="radius">The radius of the <c>CornerRadius</c> directly inside, or 0.</param>
    /// <param name="child">The element it is under.</param>
    /// <param name="stretch">Whether its box is the height it is drawn at, or its child's.</param>
    public Shadow(DeviceColor color, double blur, double offsetX, double offsetY, double spread, double opacity, double radius, Element child, bool stretch = true)
        : base("Shadow")
    {
        _color = color;
        _blur = blur;
        _offsetX = offsetX;
        _offsetY = offsetY;
        _spread = spread;
        _opacity = opacity;
        _radius = radius;
        _child = Adopt(child);
        _stretch = stretch;
    }

    public override bool ShowsPageCount => _child.ShowsPageCount;

    internal override Element? OnlyChild => _child;

    public override Measurement Measure(Size available, PageContext page)
    {
        var measurement = _child.Measure(available, page);
        return measurement.Fit == Fit.Full ? Measurement.Full(measurement.Size, this) : measurement;
    }

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        var height = _stretch ? available.Height : _child.Measure(available, page).Size.Height;
        var radius = _radius > 0 ? CornerRadii.Uniform(_radius).FitTo(available.Width, height).TopLeft.X : 0;
        var shape = new ShadowShape(
            _offsetX - _spread,
            _offsetY - _spread,
            available.Width + (2 * _spread),
            height + (2 * _spread),
            radius > 0 ? Math.Max(0, radius + _spread) : 0,
            _blur);
        if (shape.Width > 0 && shape.Height > 0 && _opacity > 0)
        {
            CmykRefusal.ThrowIfRefused(_color, page, this, available);
            canvas.DrawShadow(shape, _color, _opacity);
        }

        return _child.Draw(available, canvas, page);
    }

    public override void Reset() => _child.Reset();
}
