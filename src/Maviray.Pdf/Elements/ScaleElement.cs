using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// Content drawn x times as wide and y times as tall (spec TR-04; P3.18 plan, rulings 7 and 12). The child is laid out in
/// the space divided by the factors, and the size is its size times them. Its fit and splitting are the child's, so a
/// scaled table still splits across pages.
/// </summary>
internal sealed class ScaleElement : Element
{
    private readonly double _x;
    private readonly double _y;
    private readonly Element _child;

    /// <param name="x">The factor across: positive and finite.</param>
    /// <param name="y">The factor down: positive and finite.</param>
    /// <param name="child">The scaled element.</param>
    public ScaleElement(double x, double y, Element child)
        : base("Scale")
    {
        _x = x;
        _y = y;
        _child = Adopt(child);
    }

    public override bool ShowsPageCount => _child.ShowsPageCount;

    internal override Element? OnlyChild => _child;

    public override Measurement Measure(Size available, PageContext page)
    {
        var measurement = _child.Measure(Inner(available, _x, _y), page);
        if (measurement.Fit == Fit.None)
        {
            return measurement;
        }

        var size = Scaled(measurement.Size, _x, _y, available);
        return measurement.Fit == Fit.Full ? Measurement.Full(size, this) : measurement.WithSize(size);
    }

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        canvas.PushTransform(Transform.Scaling(_x, _y));
        var advanced = _child.Draw(Inner(available, _x, _y), canvas, page);
        canvas.PopTransform();
        return advanced;
    }

    public override void Reset() => _child.Reset();

    /// <summary>The space a child drawn at (<paramref name="x"/>, <paramref name="y"/>) gets: the space over the factors.</summary>
    internal static Size Inner(Size available, double x, double y) => new(available.Width / x, available.Height / y);

    /// <summary>
    /// A child's <paramref name="size"/> drawn at (<paramref name="x"/>, <paramref name="y"/>), each side at most the
    /// space's, as the product can pass it by a rounding (ruling 12).
    /// </summary>
    internal static Size Scaled(Size size, double x, double y, Size available) =>
        new(Math.Min(size.Width * x, available.Width), Math.Min(size.Height * y, available.Height));
}
