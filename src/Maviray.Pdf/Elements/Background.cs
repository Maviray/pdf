using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Elements;

/// <summary>
/// A colour behind a child (spec L-06). It measures as its child. On every page part it fills the width it is drawn at
/// and, by default, the height it is drawn at, so a Row's cell fills the row's height; without stretching, the child's
/// height. Then it draws the child (L-06, amended by the user's decision of 2026-11-24). In a <c>CornerRadius</c> chain it
/// fills its box rounded, and the chain's last clips its child to it (spec DC-01; P3.19 plan, ruling 6).
/// </summary>
internal sealed class Background : Element
{
    private readonly DeviceColor _color;
    private readonly Element _child;
    private readonly bool _stretch;
    private readonly Rounding? _rounding;

    /// <param name="color">The colour.</param>
    /// <param name="child">The element in front of it.</param>
    /// <param name="stretch">Whether it fills the height it is drawn at, or only its child's.</param>
    /// <param name="rounding">How it rounds its box in a <c>CornerRadius</c> chain, or null for a plain rectangle.</param>
    public Background(DeviceColor color, Element child, bool stretch = true, Rounding? rounding = null)
        : base("Background")
    {
        _color = color;
        _child = Adopt(child);
        _stretch = stretch;
        _rounding = rounding;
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
        CmykRefusal.ThrowIfRefused(_color, page, this, available);
        var height = _stretch ? available.Height : _child.Measure(available, page).Size.Height;
        if (_rounding is null)
        {
            canvas.FillRectangle(0, 0, available.Width, height, _color);
            return _child.Draw(available, canvas, page);
        }

        var radii = _rounding.RadiiOf(available.Width, height);
        var box = RoundedBox.Path(0, 0, available.Width, height, radii);
        if (radii.IsZero)
        {
            canvas.FillRectangle(0, 0, available.Width, height, _color);
        }
        else
        {
            canvas.FillPath(box, _color);
        }

        if (!_rounding.Clips)
        {
            return _child.Draw(available, canvas, page);
        }

        canvas.PushClip(box);
        var advanced = _child.Draw(available, canvas, page);
        canvas.PopClip();
        return advanced;
    }

    public override void Reset() => _child.Reset();
}
