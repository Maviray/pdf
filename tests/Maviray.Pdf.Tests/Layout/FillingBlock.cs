using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Layout;

/// <summary>
/// A test element that takes all the height it is given: it measures in full at its width and the whole available
/// height, and fills the space it is drawn in with one rectangle.
/// </summary>
internal sealed class FillingBlock(string name, double width, DeviceColor color) : Element(name)
{
    public override Measurement Measure(Size available, PageContext page) =>
        LayoutTolerance.Fits(width, available.Width)
            ? Measurement.Full(new Size(width, available.Height), this)
            : Measurement.None(this, available, new Size(width, available.Height));

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        canvas.FillRectangle(0, 0, available.Width, available.Height, color);
        return true;
    }

    public override void Reset()
    {
    }
}
