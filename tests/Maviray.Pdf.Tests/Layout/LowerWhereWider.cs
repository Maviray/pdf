using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Layout;

/// <summary>
/// A test element that is lower in a wide space than at an infinite width, as a table is that goes on over a page: it keeps
/// its first page's width there, and takes the whole width of a finite space. It never splits.
/// </summary>
internal sealed class LowerWhereWider(string name, double width, double height, double wide, double lower, DeviceColor color) : Element(name)
{
    public override Measurement Measure(Size available, PageContext page)
    {
        var size = SizeIn(available);
        return LayoutTolerance.Fits(size.Width, available.Width) && LayoutTolerance.Fits(size.Height, available.Height)
            ? Measurement.Full(size, this)
            : Measurement.None(this, available, size);
    }

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        var size = SizeIn(available);
        canvas.FillRectangle(0, 0, size.Width, size.Height, color);
        return true;
    }

    public override void Reset()
    {
    }

    private Size SizeIn(Size available) =>
        double.IsFinite(available.Width) && LayoutTolerance.Fits(wide, available.Width) ? new Size(wide, lower) : new Size(width, height);
}
