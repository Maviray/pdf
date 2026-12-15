using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// Adds an amount to its page's tally (spec CO-06), on the page where its child is drawn in full: on the page of its last
/// part, if it splits. It is measured and drawn as its child. In <see cref="Draw"/>, it measures its child at the space it
/// is drawn in, draws it, and records the amount when that measurement was <see cref="Fit.Full"/>, so the relax loop's
/// measurements add nothing (L-03; P2.16 plan, ruling 5). A <c>ShowWhen</c> that hides its content, inside it through
/// elements that hold one child, hides the amount too, as one around it does (P2.16 review; spec MN-01). It adds no name
/// to paths (ruling 4).
/// </summary>
internal sealed class Tally : Element
{
    private readonly Element _child;
    private readonly string _key;
    private readonly decimal _amount;

    /// <param name="child">The content whose amount it is.</param>
    /// <param name="key">The tally's key.</param>
    /// <param name="amount">The amount.</param>
    public Tally(Element child, string key, decimal amount)
        : base("Tally")
    {
        ArgumentNullException.ThrowIfNull(key);
        _child = Adopt(child);
        _key = key;
        _amount = amount;
    }

    public override bool ShowsPageCount => _child.ShowsPageCount;

    internal override Element? OnlyChild => _child;

    internal override string PathOfChildren => Parent?.PathOfChildren ?? string.Empty;

    public override Measurement Measure(Size available, PageContext page) => _child.Measure(available, page);

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        ArgumentNullException.ThrowIfNull(page);
        var finishes = _child.Measure(available, page).Fit == Fit.Full && !ShowWhen.HidesContent(_child, page);
        var advanced = _child.Draw(available, canvas, page);
        if (finishes)
        {
            page.Recorder?.Add(_key, _amount, _child, page);
        }

        return advanced;
    }

    public override void Reset() => _child.Reset();
}
