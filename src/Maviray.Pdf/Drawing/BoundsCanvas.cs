using Maviray.Pdf.Imaging;
using Maviray.Pdf.Text;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Drawing;

/// <summary>
/// The canvas a link draws its child through (spec LK-02; P3.6 review, Critical 1). It passes every call on, and keeps
/// the bounding box of what is drawn, from where it started: fills, text lines from their offset across their width and
/// stretch, images, drawings and link areas. The link areas and headings drawn inside it are held, and
/// <see cref="Flush"/> writes them after the element's own, so an outer link's annotation precedes an inner one's, and an
/// outer heading comes before the headings inside it (P3.7 review, Critical 1).
/// </summary>
internal sealed class BoundsCanvas : ICanvas
{
    private readonly ICanvas _inner;
    private readonly Stack<(double X, double Y)> _offsets = new();
    private readonly List<(double X, double Y, double Width, double Height, LinkTarget Target)> _links = [];
    private readonly List<(string Title, int Level, string? Section, double Y)> _headings = [];
    private double _x;
    private double _y;
    private double _left = double.PositiveInfinity;
    private double _top = double.PositiveInfinity;
    private double _right = double.NegativeInfinity;
    private double _bottom = double.NegativeInfinity;

    /// <param name="inner">The canvas every call goes on to.</param>
    public BoundsCanvas(ICanvas inner)
    {
        ArgumentNullException.ThrowIfNull(inner);
        _inner = inner;
    }

    /// <summary>Whether nothing with an area has been drawn.</summary>
    public bool IsEmpty => _left > _right;

    /// <summary>The bounding box of what was drawn, from where the canvas started: its top-left corner and its size.</summary>
    public (double X, double Y, double Width, double Height) Box => (_left, _top, _right - _left, _bottom - _top);

    public void BeginPage(double width, double height) => _inner.BeginPage(width, height);

    public void EndPage() => _inner.EndPage();

    public void PushOffset(double x, double y)
    {
        _offsets.Push((_x, _y));
        _x += x;
        _y += y;
        _inner.PushOffset(x, y);
    }

    /// <exception cref="InvalidOperationException">No offset is pushed.</exception>
    public void PopOffset()
    {
        (_x, _y) = _offsets.Count > 0 ? _offsets.Pop() : throw new InvalidOperationException("No offset is pushed.");
        _inner.PopOffset();
    }

    public void FillRectangle(double x, double y, double width, double height, RgbColor color)
    {
        Add(x, y, width, height);
        _inner.FillRectangle(x, y, width, height, color);
    }

    public void DrawTextLine(TextLayout layout, int lineIndex, double x, double y, IReadOnlyList<SpanPaint> paints, int firstRun = 0, int endRun = int.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var line = layout.Lines[lineIndex];
        Add(x + line.Offset, y, line.Width + line.Stretch, line.Height);
        _inner.DrawTextLine(layout, lineIndex, x, y, paints, firstRun, endRun);
    }

    public void DrawImage(RasterImage image, double x, double y, double width, double height)
    {
        Add(x, y, width, height);
        _inner.DrawImage(image, x, y, width, height);
    }

    public void DrawVector(VectorDrawing drawing, double x, double y)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        Add(x, y, drawing.Width * drawing.Scale, drawing.Height * drawing.Scale);
        _inner.DrawVector(drawing, x, y);
    }

    public void AddDestination(string name, double y) => _inner.AddDestination(name, y);

    /// <summary>Passes the labels on, as they label pages, not an area.</summary>
    public void LabelPages(NumberFormat format, int start) => _inner.LabelPages(format, start);

    /// <summary>Holds the heading until <see cref="Flush"/>.</summary>
    public void AddHeading(string title, int level, string? section, double y)
    {
        ArgumentNullException.ThrowIfNull(title);
        _headings.Add((title, level, section, _y + y));
    }

    /// <summary>Holds the area until <see cref="Flush"/>, and counts it in the box.</summary>
    public void AddLink(double x, double y, double width, double height, LinkTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (width > 0 && height > 0)
        {
            Add(x, y, width, height);
            _links.Add((_x + x, _y + y, width, height, target));
        }
    }

    /// <summary>Writes the held link areas and headings to the canvas it wraps, which must be back where this one started.</summary>
    public void Flush()
    {
        foreach (var (x, y, width, height, target) in _links)
        {
            _inner.AddLink(x, y, width, height, target);
        }

        foreach (var (title, level, section, y) in _headings)
        {
            _inner.AddHeading(title, level, section, y);
        }

        _links.Clear();
        _headings.Clear();
    }

    private void Add(double x, double y, double width, double height)
    {
        if (width <= 0 || height <= 0)
        {
            return;
        }

        _left = Math.Min(_left, _x + x);
        _top = Math.Min(_top, _y + y);
        _right = Math.Max(_right, _x + x + width);
        _bottom = Math.Max(_bottom, _y + y + height);
    }
}
