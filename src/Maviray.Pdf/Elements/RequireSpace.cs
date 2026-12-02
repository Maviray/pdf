using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// Requires a height before its child starts (spec TB-07), named <c>RequireSpace</c>. With less than that height, and a
/// child that doesn't fit fully in it, it is <see cref="Fit.None"/>, so the child starts on the next page. Otherwise, once
/// the child has drawn part of itself, and on a page with keep-together relaxed (TB-08), it is its child. It draws as its
/// child.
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

    public override Measurement Measure(Size available, PageContext page)
    {
        var measurement = _child.Measure(available, page);
        return measurement.Fit != Fit.Full && !_started && !page.KeepTogetherRelaxed && !LayoutTolerance.Fits(_height, available.Height)
            ? Measurement.None(this, available)
            : measurement;
    }

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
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
