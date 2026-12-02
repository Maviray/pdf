using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Tests.Layout;

/// <summary>
/// A test element that is its child, except that it names itself as the source of its child's <see cref="Fit.None"/>,
/// as a container that knows why its child can't fit may. The paging loop then can't find a <c>KeepTogether</c> inside
/// (spec TB-12).
/// </summary>
internal sealed class SourceHider : Element
{
    private readonly Element _child;

    public SourceHider(Element child)
        : base("SourceHider")
    {
        _child = Adopt(child);
    }

    public override Measurement Measure(Size available, PageContext page)
    {
        var measurement = _child.Measure(available, page);
        return measurement.Fit == Fit.None ? Measurement.None(this, available) : measurement;
    }

    public override bool Draw(Size available, ICanvas canvas, PageContext page) => _child.Draw(available, canvas, page);

    public override void Reset() => _child.Reset();
}
