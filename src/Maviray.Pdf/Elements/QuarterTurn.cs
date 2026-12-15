using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// Content turned a quarter and laid out turned (spec TR-03; P3.18 plan, ruling 7): left, counter-clockwise, so its text
/// reads upward, or right, clockwise, so it reads downward. The child is measured and drawn in the space with its sides
/// swapped, and the size is the child's, turned. It doesn't split: a child that doesn't fit in full doesn't fit, so the
/// element moves to the next page.
/// </summary>
internal sealed class QuarterTurn : Element
{
    /// <summary>Why a turned element doesn't fit when its content would split (P3.18 plan, ruling 10).</summary>
    internal const string KeptOnOnePage = "a turned element is kept on one page, and its content doesn't fit in the space.";

    private readonly bool _left;
    private readonly Element _child;

    /// <param name="left">Whether it turns counter-clockwise, or else clockwise.</param>
    /// <param name="child">The turned element.</param>
    public QuarterTurn(bool left, Element child)
        : base(left ? "TurnLeft" : "TurnRight")
    {
        _left = left;
        _child = Adopt(child);
    }

    public override bool ShowsPageCount => _child.ShowsPageCount;

    internal override Element? OnlyChild => _child;

    public override Measurement Measure(Size available, PageContext page)
    {
        var measurement = _child.Measure(Turned(available), page);
        return measurement.Fit switch
        {
            Fit.Full => Measurement.Full(Turned(measurement.Size), this),
            Fit.Partial => Measurement.None(this, available, reason: KeptOnOnePage),

            // Content that knows why it can't fit says so, from where it is (P3.18 review, minor 1).
            _ when measurement.Reason is not null => measurement,
            _ => Measurement.None(this, available, measurement.Needed is { } needed ? Turned(needed) : null),
        };
    }

    /// <remarks>Turned left, the child's (x, y) lands at (y, H − x) in the W × H box; turned right, at (W − y, x).</remarks>
    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        canvas.PushTransform(_left
            ? new Transform(0, -1, 1, 0, 0, available.Height)
            : new Transform(0, 1, -1, 0, available.Width, 0));
        var advanced = _child.Draw(Turned(available), canvas, page);
        canvas.PopTransform();
        return advanced;
    }

    public override void Reset() => _child.Reset();

    private static Size Turned(Size size) => new(size.Height, size.Width);
}
