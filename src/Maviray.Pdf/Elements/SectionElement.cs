using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// A named place (spec LK-01): the top of its child's first drawn part. It is measured and drawn as its child. When the
/// child is drawn on a page, as <c>Tally</c> decides it, the first drawing of the name in a pass reports a destination to
/// the canvas (P3.6 plan, ruling 5): at the top of what the child draws, through a <see cref="BoundsCanvas"/>, or at the
/// element's top when it draws nothing (P3.6 review, minor 3). It adds no name to its descendants' paths.
/// </summary>
internal sealed class SectionElement : Element
{
    private readonly Element _child;
    private readonly string _name;
    private readonly bool _duplicate;

    /// <param name="child">The content at the place.</param>
    /// <param name="name">The section's name, checked by the caller.</param>
    /// <param name="duplicate">Whether a page component's section took a name another place has: it throws when first
    /// measured.</param>
    public SectionElement(Element child, string name, bool duplicate = false)
        : base("Section")
    {
        ArgumentNullException.ThrowIfNull(name);
        _child = Adopt(child);
        _name = name;
        _duplicate = duplicate;
    }

    public override bool ShowsPageCount => _child.ShowsPageCount;

    internal override string PathOfChildren => Parent?.PathOfChildren ?? string.Empty;

    /// <exception cref="LayoutException">The section took a name another section has.</exception>
    public override Measurement Measure(Size available, PageContext page)
    {
        if (_duplicate)
        {
            throw LayoutErrors.Error(page, this, $"the section name '{_name}' is already used by another section.", available);
        }

        return _child.Measure(available, page);
    }

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(page);
        if (Measure(available, page).Fit == Fit.None
            || ((_child is HeadingElement heading ? heading.Child : _child) is ShowWhen condition && condition.Hides(page))
            || page.Navigation?.Place(_name, this, page) != true
            || canvas is NullCanvas or PlaceCanvas)
        {
            return _child.Draw(available, canvas, page);
        }

        var bounds = new BoundsCanvas(canvas);
        var advanced = _child.Draw(available, bounds, page);
        bounds.Flush();
        canvas.AddDestination(_name, bounds.IsEmpty ? 0 : bounds.Box.Y);
        return advanced;
    }

    public override void Reset() => _child.Reset();

    /// <summary>The section's child; a chained heading looks through it, so both see the content they mark (P3.7 review, Important 2).</summary>
    internal Element Child => _child;
}
