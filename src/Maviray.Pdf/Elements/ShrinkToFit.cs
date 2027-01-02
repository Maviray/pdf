using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// Content drawn at the largest scale, at most 1, at which it fits in full in the space over the scale (spec TR-05; P3.18
/// plan, rulings 8 and 12). The scale is 1 or a multiple of 1/1024, found by bisection, so the same content gets the same
/// scale everywhere. Its size is the child's at that scale, times the scale, and it never splits. Where no scale fits, it
/// doesn't fit, and moves to the next page.
/// <para>In a space between its size and the one it was asked in, it keeps its scale and its size. A column and an alignment
/// draw it in such a space. The scales that fit can have gaps between them, as a text with an element in a line has other
/// lines at each, and a <c>ShrinkToFit</c> inside takes the space that it gets. So a new search there could end at another
/// scale, and the element could be higher than it measured (#286).</para>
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
    /// What was found in each space on a page since the child was last drawn or reset. Parents ask often in the same
    /// one, and each scale is tried on another page, so <c>Columns</c> in the child couldn't keep their own answers.
    /// </summary>
    private readonly Dictionary<(PageContext Page, Size Available), Found?> _found = [];

    /// <summary>What the last search on each page found, for the spaces inside the one that it searched.</summary>
    private readonly Dictionary<PageContext, Found> _searched = [];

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
        var found = Search(space, page) ?? throw LayoutErrors.Error(page, this, NoScaleFits, available);
        var scale = found.Scale;
        Forget();
        if (found.Space != space)
        {
            // It was measured in both spaces, in this order, on another page. A ShrinkToFit inside keeps its scale too, if it
            // is asked in the same way on this one.
            _ = _child.Measure(ScaleElement.Inner(found.Space, scale, scale), page);
        }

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
        _searched.Clear();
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
        if (TryInFull(size, 1d / Steps, page.Quiet()) is not null)
        {
            return size;
        }

        var both = new Size(Math.Max(size.Width, smallest.Width), Math.Max(size.Height, smallest.Height));
        if (TryInFull(both, 1d / Steps, page.Quiet()) is not null)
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
    private Found? Search(Size available, PageContext page)
    {
        if (_found.TryGetValue((page, available), out var found))
        {
            return found;
        }

        found = Kept(available, page);
        if (found is null && Find(available, page) is { } searched)
        {
            _searched[page] = found = searched;
        }

        _found[(page, available)] = found;
        return found;
    }

    /// <summary>
    /// The scale and the size of the last search on the page whose space holds this one, and whose size fits in it, if the
    /// child fits in full here at that scale and is no higher than it was. In an unbounded width it may not be wider either,
    /// as the size given there can be the one at the smallest scale. A row with a <c>Flex</c> item is wider in a width than
    /// in an unbounded one. Null if there is none (#286).
    /// </summary>
    private Found? Kept(Size available, PageContext page)
    {
        if (!_searched.TryGetValue(page, out var found) || found.Size is not { } size
            || !Holds(found.Space, available) || !Holds(available, size)
            || TryInFull(available, found.Scale, found.Trial) is not { } child)
        {
            return null;
        }

        var here = ScaleElement.Scaled(child, found.Scale, found.Scale, available);
        if (!LayoutTolerance.Fits(here.Height, size.Height)
            || (double.IsPositiveInfinity(available.Width) && !LayoutTolerance.Fits(here.Width, size.Width)))
        {
            return null;
        }

        var width = Math.Min(Math.Max(here.Width, size.Width), available.Width);
        return found with { Size = new Size(width, Math.Min(size.Height, available.Height)) };
    }

    private static bool Holds(Size space, Size size) =>
        LayoutTolerance.Fits(size.Width, space.Width) && LayoutTolerance.Fits(size.Height, space.Height);

    // Ruling 8: 1 if the child fits in full at full size; otherwise the largest k / 1024 at which it does, by bisection
    // between 1 / 1024, which fits, and 1, which doesn't; null if it doesn't even at 1 / 1024. At most twelve measurements.
    // A child that throws doesn't fit there, as a row whose widths need more than the space (#281). Where it throws at
    // 1 / 1024 and at full size, its error is the one at full size.
    private Found? Find(Size available, PageContext page)
    {
        var trial = page.Quiet();
        if (TryInFull(available, 1, trial) is { } full)
        {
            return new Found(available, 1, ScaleElement.Scaled(full, 1, 1, available), trial);
        }

        Size? atSmallest;
        trial = page.Quiet();
        try
        {
            atSmallest = InFull(available, 1d / Steps, trial);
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
            var on = page.Quiet();
            if (TryInFull(available, (double)mid / Steps, on) is { } better)
            {
                (lo, fits, trial) = (mid, better, on);
            }
            else
            {
                hi = mid;
            }
        }

        var scale = (double)lo / Steps;
        var size = WithAScale(ScaleElement.Scaled(fits, scale, scale, available), smallest, available, page);
        return new Found(available, scale, size, trial);
    }

    /// <summary>The child's size at <paramref name="scale"/> if it fits in full there, and null if it doesn't or throws.</summary>
    private Size? TryInFull(Size available, double scale, PageContext trial)
    {
        try
        {
            return InFull(available, scale, trial);
        }
        catch (LayoutException)
        {
            return null;
        }
    }

    /// <summary>
    /// The child's size at <paramref name="scale"/> if it fits in full there, or null. Each scale has a
    /// <paramref name="trial"/> page of its own, as <c>Columns</c> draws its trials on one: a column takes the first space it
    /// is asked in on a page for the whole space (#278), and the space at 1/1024 isn't that of any other scale.
    /// </summary>
    private Size? InFull(Size available, double scale, PageContext trial)
    {
        var measurement = _child.Measure(ScaleElement.Inner(available, scale, scale), trial);
        return measurement.Fit == Fit.Full ? measurement.Size : null;
    }

    /// <summary>What a search found.</summary>
    /// <param name="Space">The space that was searched, which holds the one it was asked in.</param>
    /// <param name="Scale">The scale.</param>
    /// <param name="Size">The size to give, or null where the scale fits in no size.</param>
    /// <param name="Trial">The page that the scale was tried on.</param>
    private sealed record Found(Size Space, double Scale, Size? Size, PageContext Trial);
}
