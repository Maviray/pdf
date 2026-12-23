using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Writer;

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

    // The first CMYK colour the drawing paints, in drawing order, which PDF/A refuses (CM-03; P4.3 plan, ruling 7).
    private readonly DeviceColor? _cmyk;

    public CanvasElement(VectorDrawing drawing)
        : base("Canvas")
    {
        ArgumentNullException.ThrowIfNull(drawing);
        _drawing = drawing;
        _size = new Size(drawing.Width * drawing.Scale, drawing.Height * drawing.Scale);
        _cmyk = FirstCmyk(drawing.Items);
    }

    public override Measurement Measure(Size available, PageContext page) =>
        LayoutTolerance.Fits(_size.Width, available.Width) && LayoutTolerance.Fits(_size.Height, available.Height)
            ? Measurement.Full(_size, this)
            : Measurement.None(this, available, _size);

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (_cmyk is { } cmyk)
        {
            CmykRefusal.ThrowIfRefused(cmyk, page, this, available);
        }

        canvas.DrawVector(_drawing, 0, 0);
        return true;
    }

    public override void Reset()
    {
    }

    // A shape's fill, then its stroke, and a clip's items in their order. A shape or a clip with no path draws nothing, as
    // PdfCanvas.DrawItems has it, so its colours aren't refused (#223's review).
    private static DeviceColor? FirstCmyk(IReadOnlyList<VectorItem> items)
    {
        foreach (var item in items)
        {
            var found = item switch
            {
                VectorShape { Path.Commands.Count: 0 } or VectorClip { Path.Commands.Count: 0 } => null,
                VectorShape { Fill: { IsCmyk: true } fill } => fill,
                VectorShape { Stroke: { IsCmyk: true } stroke } => stroke,
                VectorClip clip => FirstCmyk(clip.Items),
                _ => null,
            };
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }
}
