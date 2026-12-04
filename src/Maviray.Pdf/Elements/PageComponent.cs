using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// A page component's place (spec CO-03), named <c>Component</c>. It composes its content from the
/// <see cref="PageInfo"/> of the page it is measured on, and keeps that content while the page's values stay the same, so
/// the relax loop's measurements reuse one composition and <see cref="Measure"/> changes nothing that can be seen (L-03).
/// <see cref="Reset"/>, which a repeating place calls after each page and the engine before each pass, resets the content
/// to its start; a page with other values composes it again. A component keeps no state, so the same values compose the
/// same content (P2.15 plan, ruling 6, as executed).
/// <list type="bullet">
/// <item>Its content is kept on one page: where it would split, it is <see cref="Fit.None"/>, so it moves on whole. It
/// doesn't relax, so content too tall for an empty page throws with its path.</item>
/// <item>After its content is drawn, it is done until it is reset.</item>
/// </list>
/// </summary>
internal sealed class PageComponent : Element
{
    private readonly Func<PageInfo, Element> _compose;
    private Element? _child;
    private PageInfo? _composedWith;
    private bool _done;

    /// <param name="compose">Builds the content for a page.</param>
    public PageComponent(Func<PageInfo, Element> compose)
        : base("Component")
    {
        ArgumentNullException.ThrowIfNull(compose);
        _compose = compose;
    }

    public override Measurement Measure(Size available, PageContext page)
    {
        if (_done)
        {
            return Measurement.Full(new Size(0, 0), this);
        }

        var measurement = ContentFor(page).Measure(available, page);
        return measurement.Fit == Fit.Partial
            ? Measurement.None(this, available, reason: "a page component is kept on one page, and its content is taller than the space.")
            : measurement;
    }

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        if (!_done)
        {
            _ = ContentFor(page).Draw(available, canvas, page);
            _done = true;
        }

        return true;
    }

    public override void Reset()
    {
        _child?.Reset();
        _done = false;
    }

    // Whether two pages tell a component the same: P2.16 adds the tallies.
    private static bool Same(PageInfo a, PageInfo b) =>
        a.Number == b.Number && a.Count == b.Count && a.IsFirst == b.IsFirst && a.IsLast == b.IsLast;

    private Element ContentFor(PageContext page)
    {
        if (_child is null || _composedWith is null || !Same(_composedWith, page.Info))
        {
            _child = Adopt(_compose(page.Info));
            _composedWith = page.Info;
        }

        return _child;
    }
}
