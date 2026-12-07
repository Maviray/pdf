using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// A heading (spec BK-01): its child's place, with a title and a level, which becomes a bookmark. It is measured and drawn
/// as its child. When the child is drawn on a page, as <c>Tally</c> decides it, the heading's first drawing in a pass
/// reports it to the canvas, at the top of what the child draws, through a <see cref="BoundsCanvas"/>, or at the element's
/// top when it draws nothing (P3.7 plan, ruling 3). A heading drawn again, by a header, a footer, a repeated row, a layer
/// or a page component, counts once, by its identity (ruling 2). It adds no name to its descendants' paths.
/// </summary>
internal sealed class HeadingElement : Element
{
    private readonly Element _child;
    private readonly string _title;
    private readonly int _level;
    private readonly string? _section;
    private readonly object _identity;

    /// <param name="child">The content at the heading's place.</param>
    /// <param name="title">The title, checked by the caller.</param>
    /// <param name="level">The level, from 1 to 6, checked by the caller.</param>
    /// <param name="section">The name of the section chained with it, or null.</param>
    /// <param name="identity">What makes two drawings the same heading, or null for the element itself.</param>
    public HeadingElement(Element child, string title, int level, string? section, object? identity = null)
        : base("Heading")
    {
        ArgumentNullException.ThrowIfNull(title);
        _child = Adopt(child);
        _title = title;
        _level = level;
        _section = section;
        _identity = identity ?? this;
    }

    public override bool ShowsPageCount => _child.ShowsPageCount;

    internal override string PathOfChildren => Parent?.PathOfChildren ?? string.Empty;

    public override Measurement Measure(Size available, PageContext page) => _child.Measure(available, page);

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(page);
        if (_child.Measure(available, page).Fit == Fit.None
            || (Unchained(_child) is ShowWhen condition && condition.Hides(page))
            || page.Navigation?.Heading(_identity, page) != true
            || canvas is NullCanvas)
        {
            return _child.Draw(available, canvas, page);
        }

        // The heading comes before the headings inside it, which the bounds hold (P3.7 review, Critical 1).
        var bounds = new BoundsCanvas(canvas);
        var advanced = _child.Draw(available, bounds, page);
        canvas.AddHeading(_title, _level, _section, bounds.IsEmpty ? 0 : bounds.Box.Y);
        bounds.Flush();
        return advanced;
    }

    /// <summary>The heading's child, or a chained section's child: the content both mark (P3.7 review, Important 2).</summary>
    internal Element Child => _child;

    private static Element Unchained(Element child) => child is SectionElement section ? section.Child : child;

    public override void Reset() => _child.Reset();
}
