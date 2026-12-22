using Maviray.Pdf.Imaging;
using Maviray.Pdf.Text;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Drawing;

/// <summary>
/// The canvas of the layout passes (spec L-04, L-10): it draws nothing, encodes no glyphs and keeps no state, so its
/// rules for pages and offsets don't apply.
/// </summary>
internal sealed class NullCanvas : ICanvas
{
    private NullCanvas()
    {
    }

    public static NullCanvas Instance { get; } = new();

    public void BeginPage(double width, double height)
    {
    }

    public void EndPage()
    {
    }

    public void PushOffset(double x, double y)
    {
    }

    public void PopOffset()
    {
    }

    public void PushTransform(Transform transform)
    {
    }

    public void PopTransform()
    {
    }

    public void FillRectangle(double x, double y, double width, double height, DeviceColor color)
    {
    }

    public void FillPath(VectorPath path, DeviceColor color)
    {
    }

    public void PushClip(VectorPath path)
    {
    }

    public void PopClip()
    {
    }

    public void DrawShadow(ShadowShape shape, DeviceColor color, double opacity)
    {
    }

    public void DrawTextLine(TextLayout layout, int lineIndex, double x, double y, IReadOnlyList<SpanPaint> paints, int firstRun = 0, int endRun = int.MaxValue)
    {
    }

    public void DrawImage(RasterImage image, double x, double y, double width, double height)
    {
    }

    public void DrawVector(VectorDrawing drawing, double x, double y)
    {
    }

    public void AddDestination(string name, double x, double y, double width, double height)
    {
    }

    public void AddLink(double x, double y, double width, double height, LinkTarget target, Transform transform)
    {
    }

    public void AddHeading(string title, int level, string? section, double x, double y, double width, double height, Transform transform)
    {
    }

    public void LabelPages(NumberFormat format, int start)
    {
    }
}
