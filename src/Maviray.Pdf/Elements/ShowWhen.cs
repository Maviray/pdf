using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// Shows its child only on the pages its condition picks (spec CO-05), named <c>ShowWhen</c>. The condition is asked on
/// each page the child would be measured on, in <see cref="Measure"/> and again in <see cref="Draw"/>, with the same page.
/// <list type="bullet">
/// <item>False: it measures <see cref="Fit.Full"/> at no size, so a Column opens no gap for it (L-06), and its draw
/// draws nothing and leaves it out until it is reset.</item>
/// <item>True: it is its child. Once the child has drawn a part, it is its child whatever the condition says, so content
/// that has started is never cut short.</item>
/// </list>
/// A repeating place, a header, a footer or a table's header and footer rows, resets it after each page, so there the
/// condition is asked on every page (P2.15 plan, ruling 5).
/// </summary>
internal sealed class ShowWhen : Element
{
    private readonly Element _child;
    private readonly Func<PageInfo, bool> _condition;
    private bool _started;
    private bool _leftOut;

    public ShowWhen(Element child, Func<PageInfo, bool> condition)
        : base("ShowWhen")
    {
        ArgumentNullException.ThrowIfNull(condition);
        _child = Adopt(child);
        _condition = condition;
    }

    public override bool ShowsPageCount => _child.ShowsPageCount;

    internal override Element? OnlyChild => _child;

    public override Measurement Measure(Size available, PageContext page) =>
        Shows(page) ? _child.Measure(available, page) : Measurement.Full(new Size(0, 0), this);

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        if (!Shows(page))
        {
            _leftOut = true;
            return true;
        }

        var advanced = _child.Draw(available, canvas, page);
        _started = true;
        return advanced;
    }

    public override void Reset()
    {
        _started = false;
        _leftOut = false;
        _child.Reset();
    }

    /// <summary>Whether it hides its child on <paramref name="page"/>.</summary>
    internal bool Hides(PageContext page) => !Shows(page);

    /// <summary>
    /// Whether a <c>ShowWhen</c> hides <paramref name="content"/> on <paramref name="page"/>: the content itself, or one
    /// reached from it through elements that hold one child (spec MN-01). A heading, a section, a tally and a link ask it
    /// of their child, so content hidden one wrapper down or deeper records nothing on that page. A <c>ShowWhen</c> that
    /// shows is passed through, and an element of several children ends the search, since its other children may show
    /// (P3.17 plan, rulings 1 to 3).
    /// </summary>
    internal static bool HidesContent(Element content, PageContext page)
    {
        for (var element = content; element is not null; element = element.OnlyChild)
        {
            if (element is ShowWhen condition && condition.Hides(page))
            {
                return true;
            }
        }

        return false;
    }

    private bool Shows(PageContext page) => !_leftOut && (_started || _condition(page.Info));
}
