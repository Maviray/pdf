using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// Requires a height before its child starts (spec TB-07), named <c>RequireSpace</c>. With less than that height, and a
/// child that doesn't fit fully in it, it is <see cref="Fit.None"/>, so the child starts on the next page. Otherwise, once
/// the child has drawn part of itself, and on a page that relaxes it (TB-08 and TB-12), it is its child. It draws as its
/// child. Its first draw on a page that relaxes it reports <c>KeepTogetherBroken</c> where it would have been
/// <see cref="Fit.None"/>, judged at the size it is drawn at (P2.8 plan, rulings 3 and 4).
/// <para>
/// Before the child has drawn anything, a child that splits short of the height it has still takes that height, up to
/// the space, as <c>MinHeight</c> does. Containers draw an item at the height it measured, and there it must measure the
/// same (L-03): reporting the child's own height would make it <see cref="Fit.None"/> there (P2.8 review).
/// </para>
/// </summary>
internal sealed class RequireSpace : Element
{
    private readonly double _height;
    private readonly Element _child;
    private bool _started;

    /// <param name="height">The height it requires, in points: zero or more, and finite.</param>
    /// <param name="child">The content.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="height"/> is negative or not finite.</exception>
    public RequireSpace(double height, Element child)
        : base("RequireSpace")
    {
        if (!(double.IsFinite(height) && height >= 0))
        {
            throw new ArgumentOutOfRangeException(nameof(height), height, "A length must be zero or more, and finite.");
        }

        _height = height;
        _child = Adopt(child);
    }

    public override bool ShowsPageCount => _child.ShowsPageCount;

    internal override Element? OnlyChild => _child;

    public override bool KeepsTogether => true;

    public override Measurement Measure(Size available, PageContext page)
    {
        var measurement = _child.Measure(available, page);
        if (_started)
        {
            return measurement;
        }

        if (Short(measurement, available))
        {
            return page.Relaxes(this) ? measurement : Measurement.None(this, available);
        }

        return measurement.Fit == Fit.Partial
            ? measurement.WithSize(new Size(measurement.Size.Width, Math.Max(measurement.Size.Height, Math.Min(_height, available.Height))))
            : measurement;
    }

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        if (!_started && page.Relaxes(this) && Short(_child.Measure(available, page), available))
        {
            page.Diagnostics?.KeepTogetherBroken(
                $"Page {page.PageNumber} > {Path}",
                page.PageNumber,
                $"it requires {LayoutErrors.Length(_height)}, more than the page has for it, so its content starts here anyway.");
        }

        var advanced = _child.Draw(available, canvas, page);
        _started = true;
        return advanced;
    }

    public override void Reset()
    {
        _started = false;
        _child.Reset();
    }

    /// <summary>Whether it has less than its height, and a child that doesn't fit fully in what it has.</summary>
    private bool Short(Measurement child, Size available) => child.Fit != Fit.Full && !LayoutTolerance.Fits(_height, available.Height);
}
