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

    /// <summary>Why it doesn't fit when its content has a scale in an unbounded space, and none in the size it takes (#281).</summary>
    internal const string NoScaleInItsSize =
        "no scale fits it in full in the size that it takes. "
        + "Give it a width and a height, which a Row's Auto item, an element in a line of text and an item of a wrap don't.";

    private const int Steps = 1024;

    private readonly Element _child;

    /// <summary>
    /// What the search found in each space on a page since the child was last drawn or reset. Parents ask often in the same
    /// one, and each scale is tried on another page, so <c>Columns</c> in the child couldn't keep their own answers.
    /// </summary>
    private readonly Dictionary<(PageContext Page, Size Available), (double Scale, Size? Size)?> _found = [];

    /// <summary>The last size that it gave. Null once the child is drawn or reset.</summary>
    private Size? _given;

    /// <param name="child">The element to shrink.</param>
    public ShrinkToFit(Element child)
        : base("ShrinkToFit")
    {
        _child = Adopt(child);
    }

    public override bool ShowsPageCount => _child.ShowsPageCount;

    internal override Element? OnlyChild => _child;

    public override Measurement Measure(Size available, PageContext page)
    {
        if (Search(available, page) is not { } found)
        {
            return Measurement.None(this, available, reason: NoScaleFits);
        }

        if (found.Size is not { } size)
        {
            return Measurement.None(this, available, reason: NoScaleInItsSize);
        }

        _given = size;
        return Measurement.Full(size, this);
    }

    /// <exception cref="LayoutException">No scale fits, neither in the space nor in the size that it gave last.</exception>
    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        ArgumentNullException.ThrowIfNull(canvas);

        // A Row draws its items at its own height. That can be more than an item took, and a turned box of a ratio, which is
        // wider where it is higher, can then fit at no scale. It is drawn in the size that it took.
        var space = Search(available, page) is null && _given is { } given
            && LayoutTolerance.Fits(given.Width, available.Width) && LayoutTolerance.Fits(given.Height, available.Height)
            ? given : available;
        var scale = Search(space, page)?.Scale ?? throw LayoutErrors.Error(page, this, NoScaleFits, available);
        Forget();
        canvas.PushTransform(Transform.Scaling(scale, scale));
        var advanced = _child.Draw(ScaleElement.Inner(space, scale, scale), canvas, page);
        canvas.PopTransform();
        return advanced;
    }

    public override void Reset()
    {
        Forget();
        _child.Reset();
    }

    private void Forget()
    {
        _found.Clear();
        _given = null;
    }

    /// <summary>
    /// The size to give for content that was shrunk to <paramref name="size"/>: one in which the search finds a scale again,
    /// as an alignment, a row and a column draw it there (L-03, #281). A box of a ratio with a padding around it needs more
    /// height for the same width at a smaller scale, so the smallest one can fail in the size itself. Then it is as large as
    /// both need, or else the whole space. An unbounded space can't be a size, and there it is the smallest scale's, unless
    /// that scale is the only one that fits in it, which no one could read: then it is null.
    /// </summary>
    private Size? WithAScale(Size size, Size smallest, Size available, PageContext page)
    {
        if (TryInFull(size, 1d / Steps, page) is not null)
        {
            return size;
        }

        var both = new Size(Math.Max(size.Width, smallest.Width), Math.Max(size.Height, smallest.Height));
        if (TryInFull(both, 1d / Steps, page) is not null)
        {
            return both;
        }

        if (double.IsFinite(available.Width) && double.IsFinite(available.Height))
        {
            return available;
        }

        return Search(smallest, page) is { Scale: > 1d / Steps } ? smallest : null;
    }

    /// <summary>The scale in this space, and the size to give for it, or null where none fits it as a size.</summary>
    private (double Scale, Size? Size)? Search(Size available, PageContext page)
    {
        if (!_found.TryGetValue((page, available), out var found))
        {
            found = Find(available, page);
            _found[(page, available)] = found;
        }

        return found;
    }

    // Ruling 8: 1 if the child fits in full at full size; otherwise the largest k / 1024 at which it does, by bisection
    // between 1 / 1024, which fits, and 1, which doesn't; null if it doesn't even at 1 / 1024. At most twelve measurements.
    // A child that throws doesn't fit there, as a row whose widths need more than the space (#281). Where it throws at
    // 1 / 1024 and at full size, its error is the one at full size.
    private (double Scale, Size? Size)? Find(Size available, PageContext page)
    {
        if (TryInFull(available, 1, page) is { } full)
        {
            return (1, ScaleElement.Scaled(full, 1, 1, available));
        }

        Size? atSmallest;
        try
        {
            atSmallest = InFull(available, 1d / Steps, page);
        }
        catch (LayoutException)
        {
            _ = _child.Measure(available, page);
            throw;
        }

        if (atSmallest is not { } fits)
        {
            return null;
        }

        var smallest = ScaleElement.Scaled(fits, 1d / Steps, 1d / Steps, available);
        var (lo, hi) = (1, Steps);
        while (hi - lo > 1)
        {
            var mid = (lo + hi) / 2;
            if (TryInFull(available, (double)mid / Steps, page) is { } better)
            {
                (lo, fits) = (mid, better);
            }
            else
            {
                hi = mid;
            }
        }

        var scale = (double)lo / Steps;
        return (scale, WithAScale(ScaleElement.Scaled(fits, scale, scale, available), smallest, available, page));
    }

    /// <summary>The child's size at <paramref name="scale"/> if it fits in full there, and null if it doesn't or throws.</summary>
    private Size? TryInFull(Size available, double scale, PageContext page)
    {
        try
        {
            return InFull(available, scale, page);
        }
        catch (LayoutException)
        {
            return null;
        }
    }

    /// <summary>
    /// The child's size at <paramref name="scale"/> if it fits in full there, or null. It is asked on a page of its own, as
    /// <c>Columns</c> draws its trials on one: a column takes the first space it is asked in on a page for the whole space
    /// (#278), and the space at 1/1024 isn't that of any other scale.
    /// </summary>
    private Size? InFull(Size available, double scale, PageContext page)
    {
        var measurement = _child.Measure(ScaleElement.Inner(available, scale, scale), page.Quiet());
        return measurement.Fit == Fit.Full ? measurement.Size : null;
    }
}
