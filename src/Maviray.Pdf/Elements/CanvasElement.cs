using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// A canvas's recorded drawing (spec VG-04; P2.21 plan, ruling 7), named <c>Canvas</c> in paths. It has a fixed size and
/// never splits: it fits whole, or measures <see cref="Fit.None"/> with its size, so it moves to the next page, and on a
/// page where nothing was drawn the paging loop's error names it. It draws at the top-left corner of its space.
/// </summary>
internal sealed class CanvasElement : Element
{
    private readonly VectorDrawing _drawing;
    private readonly Size _size;

    public CanvasElement(VectorDrawing drawing)
        : base("Canvas")
    {
        ArgumentNullException.ThrowIfNull(drawing);
        _drawing = drawing;
        _size = new Size(drawing.Width * drawing.Scale, drawing.Height * drawing.Scale);
    }

    public override Measurement Measure(Size available, PageContext page) =>
        LayoutTolerance.Fits(_size.Width, available.Width) && LayoutTolerance.Fits(_size.Height, available.Height)
            ? Measurement.Full(_size, this)
            : Measurement.None(this, available, _size);

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        canvas.DrawVector(_drawing, 0, 0);
        return true;
    }

    public override void Reset()
    {
    }
}
