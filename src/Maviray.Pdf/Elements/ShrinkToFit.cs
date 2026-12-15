using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// Content drawn at the largest scale, at most 1, at which it fits in full in the space over the scale (spec TR-05; P3.18
/// plan, rulings 8 and 12). The scale is 1 or a multiple of 1/1024, found by bisection, so the same content gets the same
/// scale everywhere. Its size is the child's at that scale, times the scale, and it never splits. Where no scale fits, it
/// doesn't fit, and moves to the next page.
/// </summary>
internal sealed class ShrinkToFit : Element
{
    /// <summary>Why it doesn't fit when no scale does (P3.18 plan, ruling 10).</summary>
    internal const string NoScaleFits = "it doesn't fit in full even at the smallest scale, 1/1024.";

    private const int Steps = 1024;

    private readonly Element _child;

    /// <param name="child">The element to shrink.</param>
    public ShrinkToFit(Element child)
        : base("ShrinkToFit")
    {
        _child = Adopt(child);
    }

    public override bool ShowsPageCount => _child.ShowsPageCount;

    internal override Element? OnlyChild => _child;

    public override Measurement Measure(Size available, PageContext page) =>
        Search(available, page) is { } found
            ? Measurement.Full(ScaleElement.Scaled(found.Child.Size, found.Scale, found.Scale, available), this)
            : Measurement.None(this, available, reason: NoScaleFits);

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        var scale = Search(available, page)?.Scale ?? 1;
        canvas.PushTransform(Transform.Scaling(scale, scale));
        var advanced = _child.Draw(ScaleElement.Inner(available, scale, scale), canvas, page);
        canvas.PopTransform();
        return advanced;
    }

    public override void Reset() => _child.Reset();

    // Ruling 8: 1 if the child fits in full at full size; otherwise the largest k / 1024 at which it does, by bisection
    // between 1 / 1024, which fits, and 1, which doesn't; null if it doesn't even at 1 / 1024. At most twelve measurements,
    // and none kept (L-03).
    private (double Scale, Measurement Child)? Search(Size available, PageContext page)
    {
        if (InFull(1) is { } full)
        {
            return (1, full);
        }

        if (InFull(1d / Steps) is not { } fits)
        {
            return null;
        }

        var (lo, hi) = (1, Steps);
        while (hi - lo > 1)
        {
            var mid = (lo + hi) / 2;
            if (InFull((double)mid / Steps) is { } better)
            {
                (lo, fits) = (mid, better);
            }
            else
            {
                hi = mid;
            }
        }

        return ((double)lo / Steps, fits);

        Measurement? InFull(double scale)
        {
            var measurement = _child.Measure(ScaleElement.Inner(available, scale, scale), page);
            return measurement.Fit == Fit.Full ? measurement : null;
        }
    }
}
