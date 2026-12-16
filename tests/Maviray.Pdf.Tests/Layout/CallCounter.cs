using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Tests.Layout;

/// <summary>
/// A test element that counts the measures and draws it is given, and passes each to its child. Columns' tests use it to
/// see how often a column's child is drawn again (P3.21 plan, rulings 3 and 5).
/// </summary>
internal sealed class CallCounter : Element
{
    private readonly Element _child;

    public CallCounter(Element child)
        : base("Counter")
    {
        _child = Adopt(child);
    }

    public int Measures { get; private set; }

    public int Draws { get; private set; }

    public override bool ShowsPageCount => _child.ShowsPageCount;

    public override Measurement Measure(Size available, PageContext page)
    {
        Measures++;
        return _child.Measure(available, page);
    }

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        Draws++;
        return _child.Draw(available, canvas, page);
    }

    public override void Reset() => _child.Reset();
}
