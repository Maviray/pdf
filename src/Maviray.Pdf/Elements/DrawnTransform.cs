using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// Content drawn through one transform of the box it is drawn in (spec TR-01, TR-02, TR-04; P3.18 plan, ruling 7):
/// turned about the box's centre, moved, or mirrored. Its layout is its child's, measured and drawn in the same space,
/// and the transform moves only where the marks land, so the content may draw over its neighbours. A child that splits
/// is drawn part by part, each through the transform of its own box.
/// </summary>
internal sealed class DrawnTransform : Element
{
    private readonly Func<Size, Transform> _transform;
    private readonly Element _child;

    private DrawnTransform(string name, Func<Size, Transform> transform, Element child)
        : base(name)
    {
        _transform = transform;
        _child = Adopt(child);
    }

    public override bool ShowsPageCount => _child.ShowsPageCount;

    internal override Element? OnlyChild => _child;

    /// <summary>Turns <paramref name="child"/> clockwise by <paramref name="degrees"/>, finite, about its box's centre.</summary>
    public static DrawnTransform Rotate(double degrees, Element child) => new(
        "Rotate",
        box => Transform.Translation(-box.Width / 2, -box.Height / 2)
            .Then(Transform.Rotation(degrees))
            .Then(Transform.Translation(box.Width / 2, box.Height / 2)),
        child);

    /// <summary>Moves <paramref name="child"/> right by <paramref name="x"/> and down by <paramref name="y"/> points.</summary>
    public static DrawnTransform Translate(double x, double y, Element child) => new("Translate", _ => Transform.Translation(x, y), child);

    /// <summary>Mirrors <paramref name="child"/> left to right in its box.</summary>
    public static DrawnTransform FlipHorizontal(Element child) =>
        new("FlipHorizontal", box => new Transform(-1, 0, 0, 1, box.Width, 0), child);

    /// <summary>Mirrors <paramref name="child"/> top to bottom in its box.</summary>
    public static DrawnTransform FlipVertical(Element child) =>
        new("FlipVertical", box => new Transform(1, 0, 0, -1, 0, box.Height), child);

    public override Measurement Measure(Size available, PageContext page)
    {
        var measurement = _child.Measure(available, page);
        return measurement.Fit == Fit.Full ? Measurement.Full(measurement.Size, this) : measurement;
    }

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        canvas.PushTransform(_transform(available));
        var advanced = _child.Draw(available, canvas, page);
        canvas.PopTransform();
        return advanced;
    }

    public override void Reset() => _child.Reset();
}
