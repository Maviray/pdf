using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Layout;

/// <summary>
/// A test element that fits nothing at an infinite width in a height above <paramref name="highest"/>, as a box of a ratio
/// whose content is too high for it there. In a bounded width it is as wide as it can be, up to its own width.
/// </summary>
internal sealed class PickyAtInfiniteWidth(string name, double width, double height, double highest, DeviceColor color) : Element(name)
{
    public override Measurement Measure(Size available, PageContext page)
    {
        var size = new Size(Math.Min(width, available.Width), height);
        return LayoutTolerance.Fits(height, available.Height) && (double.IsFinite(available.Width) || available.Height <= highest)
            ? Measurement.Full(size, this)
            : Measurement.None(this, available, size);
    }

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        canvas.FillRectangle(0, 0, Math.Min(width, available.Width), height, color);
        return true;
    }

    public override void Reset()
    {
    }
}
