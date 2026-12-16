using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// A link over its child (spec LK-02): on each page the child is drawn on, as <c>Tally</c> decides it, the area the child
/// draws there leads to the target. The child draws through a <see cref="BoundsCanvas"/>, whose box is that area, so a
/// child its container aligns or stretches is covered where it is drawn; a child that draws nothing keeps its measured
/// size at the link's corner (P3.6 review, Critical 1). Link areas inside it are written after its own. A link to a
/// section reports to the pass's recorder, which finds names no section has (P3.6 plan, ruling 9). The layout passes
/// write nothing, so they skip the tracking. Content that a <c>ShowWhen</c> hides, inside it through elements that hold
/// one child, makes no area and reports no target on that page (spec MN-01). It adds no name to its descendants' paths.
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

    internal override Element? OnlyChild => _child;

    internal override string PathOfChildren => Parent?.PathOfChildren ?? string.Empty;

    public override Measurement Measure(Size available, PageContext page) => _child.Measure(available, page);

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(page);
        var measurement = _child.Measure(available, page);
        if (measurement.Fit == Fit.None || ShowWhen.HidesContent(_child, page))
        {
            return _child.Draw(available, canvas, page);
        }

        if (_target is SectionTarget section)
        {
            page.Navigation?.Linked(section.Name, this, page);
        }

        if (canvas is NullCanvas or PlaceCanvas)
        {
            return _child.Draw(available, canvas, page);
        }

        var bounds = new BoundsCanvas(canvas);
        var advanced = _child.Draw(available, bounds, page);
        var (x, y, width, height) = bounds.IsEmpty ? (0, 0, measurement.Size.Width, measurement.Size.Height) : bounds.Box;
        canvas.AddLink(x, y, width, height, _target, Transform.Identity);
        bounds.Flush();
        return advanced;
    }

    public override void Reset() => _child.Reset();
}
