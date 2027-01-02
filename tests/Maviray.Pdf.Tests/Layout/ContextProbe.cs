using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Tests.Layout;

/// <summary>A test element of a fixed size that records the page and the size of every draw, in order.</summary>
internal sealed class ContextProbe(string name, double width, double height) : Element(name)
{
    /// <summary>Each draw's page and the size it was drawn in.</summary>
    public List<(PageContext Page, Size Size)> Draws { get; } = [];

    public override Measurement Measure(Size available, PageContext page)
    {
        var size = new Size(width, height);
        return LayoutTolerance.Fits(width, available.Width) && LayoutTolerance.Fits(height, available.Height)
            ? Measurement.Full(size, this)
            : Measurement.None(this, available, size);
    }

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        Draws.Add((page, available));
        return true;
    }

    public override void Reset()
    {
    }
}
