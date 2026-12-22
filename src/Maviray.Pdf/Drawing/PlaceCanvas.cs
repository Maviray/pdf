using Maviray.Pdf.Imaging;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Text;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Drawing;

/// <summary>
/// The canvas of the layout passes when they settle places (spec TC-02; P3.8 plan, ruling 3). It draws nothing, as the
/// <see cref="NullCanvas"/> does, but counts the pages and keeps each page's height, the offsets and the transforms, so a
/// heading reports its page and its top, in PDF space as <see cref="PdfCanvas"/> gives it, to the pass's recorder (P3.18
/// plan, ruling 6).
/// </summary>
internal sealed class PlaceCanvas : ICanvas
{
    private readonly NavigationRecorder _recorder;
    private readonly Stack<(double X, double Y)> _offsets = new();
    private TransformStack? _transforms;
    private int _page;
    private double _height;
    private double _x;
    private double _y;

    /// <param name="recorder">Where the pass's headings go.</param>
    public PlaceCanvas(NavigationRecorder recorder)
    {
        ArgumentNullException.ThrowIfNull(recorder);
        _recorder = recorder;
    }

    public void BeginPage(double width, double height)
    {
        _page++;
        _height = height;
        _offsets.Clear();
        _transforms = null;
        _x = 0;
        _y = 0;
    }

    public void EndPage()
    {
    }

    public void PushOffset(double x, double y)
    {
        _offsets.Push((_x, _y));
        _x += x;
        _y += y;
    }

    /// <exception cref="InvalidOperationException">No offset is pushed.</exception>
    public void PopOffset() =>
        (_x, _y) = _offsets.Count > 0 ? _offsets.Pop() : throw new InvalidOperationException("No offset is pushed.");

    public void PushTransform(Transform transform) => (_transforms ??= new()).Push(transform, _x, _y);

    /// <exception cref="InvalidOperationException">No transform is pushed.</exception>
    public void PopTransform() => (_transforms ??= new()).Pop();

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

    /// <summary>Draws nothing: a layout pass writes no labels.</summary>
    public void LabelPages(NumberFormat format, int start)
    {
    }

    /// <summary>
    /// Records the heading in the pass's recorder, on the current page, at its top in PDF space: the highest point of its
    /// box as drawn, by <see cref="PdfCanvas"/>'s expressions (TR-01).
    /// </summary>
    public void AddHeading(string title, int level, string? section, double x, double y, double width, double height, Transform transform)
    {
        var top = TransformStack.Untransformed(_transforms, transform)
            ? _height - (_y + y)
            : _height - TransformStack.Through(_transforms, transform, _x, _y).TopOfBox(x, y, width, height);
        _recorder.HeadingPlaced(new PlacedHeading(title, level, section, _page, top));
    }
}
