using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// What a <c>CornerRadius</c> call leaves in the tree (spec DC-01; P3.19 plan, ruling 7). It measures as its child. Its
/// node rounds the chain of borders and backgrounds directly inside it; with no chain, it clips its child on every page
/// part to the box it is drawn in, rounded by the radius.
/// </summary>
internal sealed class CornerRadius : Element
{
    private readonly double _radius;
    private readonly bool _clips;
    private readonly Element _child;

    /// <param name="radius">The radius in points, above 0.</param>
    /// <param name="clips">Whether it clips its child, as it does when no border or background is directly inside it.</param>
    /// <param name="child">The element it rounds.</param>
    public CornerRadius(double radius, bool clips, Element child)
        : base("CornerRadius")
    {
        _radius = radius;
        _clips = clips;
        _child = Adopt(child);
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
        if (!_clips)
        {
            return _child.Draw(available, canvas, page);
        }

        var radii = CornerRadii.Uniform(_radius).FitTo(available.Width, available.Height);
        canvas.PushClip(RoundedBox.Path(0, 0, available.Width, available.Height, radii));
        var advanced = _child.Draw(available, canvas, page);
        canvas.PopClip();
        return advanced;
    }

    public override void Reset() => _child.Reset();
}
