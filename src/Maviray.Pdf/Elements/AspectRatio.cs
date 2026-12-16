using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// A box <c>ratio</c> times as wide as it is tall (spec TR-06; P3.18 plan, rulings 7 and 9): the width of the space and
/// the height that gives the ratio, or in an unbounded width, the height of the space and the width that gives it. The
/// child gets the box as <c>Width(w).Height(h)</c> would give it, and the size is the box. A box taller than the space
/// doesn't fit, and a space unbounded both ways is an error.
/// </summary>
internal sealed class AspectRatio : Element
{
    /// <summary>Why a box can't be made in a space unbounded both ways (P3.18 plan, ruling 10).</summary>
    internal const string NeedsABound = "an aspect ratio needs a bounded width or a bounded height.";

    private readonly double _ratio;
    private readonly Element _child;

    /// <param name="ratio">The width over the height: positive and finite.</param>
    /// <param name="child">The element in the box.</param>
    public AspectRatio(double ratio, Element child)
        : base("AspectRatio")
    {
        _ratio = ratio;
        _child = Adopt(child);
    }

    public override bool ShowsPageCount => _child.ShowsPageCount;

    internal override Element? OnlyChild => _child;

    /// <exception cref="LayoutException">The space is unbounded both ways.</exception>
    public override Measurement Measure(Size available, PageContext page)
    {
        var box = Box(available, page);
        if (!LayoutTolerance.Fits(box.Height, available.Height))
        {
            return Measurement.None(this, available, box);
        }

        var measurement = _child.Measure(box, page);
        return measurement.Fit switch
        {
            Fit.None => measurement,
            Fit.Full => Measurement.Full(box, this),
            _ => measurement.WithSize(box),
        };
    }

    public override bool Draw(Size available, ICanvas canvas, PageContext page) => _child.Draw(Box(available, page), canvas, page);

    public override void Reset() => _child.Reset();

    private Size Box(Size available, PageContext page)
    {
        if (!double.IsPositiveInfinity(available.Width))
        {
            return new(available.Width, available.Width / _ratio);
        }

        return !double.IsPositiveInfinity(available.Height)
            ? new(available.Height * _ratio, available.Height)
            : throw LayoutErrors.Error(page, this, NeedsABound, available);
    }
}
