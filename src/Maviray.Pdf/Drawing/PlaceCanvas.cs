using Maviray.Pdf.Imaging;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Text;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Drawing;

/// <summary>
/// The canvas of the layout passes when they settle places (spec TC-02; P3.8 plan, ruling 3). It draws nothing, as the
/// <see cref="NullCanvas"/> does, but counts the pages and keeps each page's height and the offsets, so a heading reports
/// its page and its top, in PDF space as <see cref="PdfCanvas"/> gives it, to the pass's recorder.
/// </summary>
internal sealed class PlaceCanvas : ICanvas
{
    private readonly NavigationRecorder _recorder;
    private readonly Stack<double> _offsets = new();
    private int _page;
    private double _height;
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
        _y = 0;
    }

    public void EndPage()
    {
    }

    public void PushOffset(double x, double y)
    {
        _offsets.Push(_y);
        _y += y;
    }

    /// <exception cref="InvalidOperationException">No offset is pushed.</exception>
    public void PopOffset() => _y = _offsets.Count > 0 ? _offsets.Pop() : throw new InvalidOperationException("No offset is pushed.");

    public void FillRectangle(double x, double y, double width, double height, RgbColor color)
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

    public void AddDestination(string name, double y)
    {
    }

    public void AddLink(double x, double y, double width, double height, LinkTarget target)
    {
    }

    /// <summary>Draws nothing: a layout pass writes no labels.</summary>
    public void LabelPages(NumberFormat format, int start)
    {
    }

    /// <summary>Records the heading in the pass's recorder, on the current page, at its top in PDF space.</summary>
    public void AddHeading(string title, int level, string? section, double y) =>
        _recorder.HeadingPlaced(new PlacedHeading(title, level, section, _page, _height - (_y + y)));
}
