using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// Keeps its child together (spec TB-07), named <c>KeepTogether</c>. It is measured as its child, except that a split is
/// <see cref="Fit.None"/>, so the child moves to the next page whole. Once the child has drawn part of itself, and on a
/// page that relaxes it (TB-08 and TB-12), it is its child. It draws as its child. Its first draw on a page that relaxes
/// it reports <c>KeepTogetherBroken</c> when its child splits there (P2.8 plan, ruling 3).
/// </summary>
internal sealed class KeepTogether : Element
{
    private readonly Element _child;
    private bool _started;

    public KeepTogether(Element child)
        : base("KeepTogether")
    {
        _child = Adopt(child);
    }

    public override bool ShowsPageCount => _child.ShowsPageCount;

    internal override Element? OnlyChild => _child;

    public override bool KeepsTogether => true;

    public override Measurement Measure(Size available, PageContext page)
    {
        var measurement = _child.Measure(available, page);
        return measurement.Fit == Fit.Partial && !_started && !page.Relaxes(this)
            ? Measurement.None(this, available)
            : measurement;
    }

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        if (!_started && page.Relaxes(this) && _child.Measure(available, page).Fit == Fit.Partial)
        {
            page.Diagnostics?.KeepTogetherBroken(
                $"Page {page.PageNumber} > {Path}",
                page.PageNumber,
                "its content doesn't fit on one page, so it splits across pages.");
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
}
