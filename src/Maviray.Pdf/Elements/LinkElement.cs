using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// A link over its child (spec LK-02): on each page the child is drawn on, as <c>Tally</c> decides it, the area of the
/// child's measured size there leads to the target. It reports the area to the canvas before the child draws, so an
/// outer link's annotation precedes an inner one's, and a link to a section to the pass's recorder, which finds names
/// no section has (P3.6 plan, rulings 5 and 9). It adds no name to its descendants' paths.
/// </summary>
internal sealed class LinkElement : Element
{
    private readonly Element _child;
    private readonly LinkTarget _target;

    /// <param name="child">The content the link covers.</param>
    /// <param name="target">Where it leads.</param>
    public LinkElement(Element child, LinkTarget target)
        : base("Link")
    {
        ArgumentNullException.ThrowIfNull(target);
        _child = Adopt(child);
        _target = target;
    }

    public override bool ShowsPageCount => _child.ShowsPageCount;

    internal override string PathOfChildren => Parent?.PathOfChildren ?? string.Empty;

    public override Measurement Measure(Size available, PageContext page) => _child.Measure(available, page);

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(page);
        var measurement = _child.Measure(available, page);
        if (measurement.Fit != Fit.None && !(_child is ShowWhen condition && condition.Hides(page)))
        {
            canvas.AddLink(0, 0, measurement.Size.Width, measurement.Size.Height, _target);
            if (_target is SectionTarget section)
            {
                page.Navigation?.Linked(section.Name, this, page);
            }
        }

        return _child.Draw(available, canvas, page);
    }

    public override void Reset() => _child.Reset();
}
