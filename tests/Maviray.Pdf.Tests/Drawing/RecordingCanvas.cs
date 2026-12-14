using Maviray.Pdf.Drawing;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Text;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Drawing;

/// <summary>
/// A canvas for tests (spec L-10): it records every call at its absolute position, so layout tests assert positions
/// without a PDF. It keeps the PDF canvas's rules for pages and offsets, so a layout that breaks them fails here too.
/// </summary>
internal sealed class RecordingCanvas : ICanvas
{
    /// <summary>The most pages it takes, so a layout that pages forever fails its test instead of hanging it.</summary>
    public const int MaxPages = 1000;

    private readonly Stack<(double X, double Y)> _offsets = new();
    private RecordedPage? _page;
    private double _x;
    private double _y;

    public List<RecordedPage> Pages { get; } = [];

    public void BeginPage(double width, double height)
    {
        if (_page is not null)
        {
            throw new InvalidOperationException("A page is already open.");
        }

        if (Pages.Count == MaxPages)
        {
            throw new InvalidOperationException($"The layout asked for more than {MaxPages} pages.");
        }

        _page = new RecordedPage(width, height, []);
        Pages.Add(_page);
    }

    public void EndPage()
    {
        _ = Page();
        if (_offsets.Count > 0)
        {
            throw new InvalidOperationException($"{_offsets.Count} offsets are still pushed at the end of the page.");
        }

        _page = null;
    }

    public void PushOffset(double x, double y)
    {
        _ = Page();
        _offsets.Push((_x, _y));
        _x += x;
        _y += y;
    }

    public void PopOffset()
    {
        if (_offsets.Count == 0)
        {
            throw new InvalidOperationException("No offset is pushed.");
        }

        (_x, _y) = _offsets.Pop();
    }

    public void FillRectangle(double x, double y, double width, double height, RgbColor color) =>
        Page().Calls.Add(new CanvasCall("Rectangle", _x + x, _y + y, width, height, color));

    public void DrawTextLine(TextLayout layout, int lineIndex, double x, double y, IReadOnlyList<SpanPaint> paints, int firstRun = 0, int endRun = int.MaxValue) =>
        Page().Calls.Add(new CanvasCall("TextLine", _x + x, _y + y, Layout: layout, LineIndex: lineIndex, Paints: paints, FirstRun: firstRun, EndRun: endRun));

    public void DrawImage(RasterImage image, double x, double y, double width, double height) =>
        Page().Calls.Add(new CanvasCall("Image", _x + x, _y + y, width, height, Image: image));

    public void DrawVector(VectorDrawing drawing, double x, double y) =>
        Page().Calls.Add(new CanvasCall("Vector", _x + x, _y + y, drawing.Width * drawing.Scale, drawing.Height * drawing.Scale, Drawing: drawing));

    public void AddDestination(string name, double y) =>
        Page().Calls.Add(new CanvasCall("Destination", _x, _y + y, Name: name));

    public void AddHeading(string title, int level, string? section, double y) =>
        Page().Calls.Add(new CanvasCall("Heading", _x, _y + y, Name: title, Level: level, Section: section));

    public void AddLink(double x, double y, double width, double height, LinkTarget target) =>
        Page().Calls.Add(new CanvasCall("Link", _x + x, _y + y, width, height, Target: target));

    public void LabelPages(NumberFormat format, int start) =>
        Page().Calls.Add(new CanvasCall("Labels", 0, 0, Name: format.ToString(), Level: start));

    private RecordedPage Page() => _page ?? throw new InvalidOperationException("No page is open.");
}
