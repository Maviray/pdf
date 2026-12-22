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
/// <para>
/// Transforms pass on too, and it keeps its own stack of them, from where it started. Through one, an area counts by
/// the bounding box of its turned corners, and a held link or heading keeps its own rectangle or edge with the map it was
/// added in, which <see cref="Flush"/> passes on (P3.18 plan, ruling 5).
/// </para>
/// </summary>
internal sealed class BoundsCanvas : ICanvas
{
    private readonly ICanvas _inner;
    private readonly Stack<(double X, double Y)> _offsets = new();
    private TransformStack? _transforms;
    private readonly List<(double X, double Y, double Width, double Height, LinkTarget Target, Transform Transform)> _links = [];
    private readonly List<(string Title, int Level, string? Section, double X, double Y, double Width, double Height, Transform Transform)> _headings = [];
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

    public void PushTransform(Transform transform)
    {
        (_transforms ??= new()).Push(transform, _x, _y);
        _inner.PushTransform(transform);
    }

    /// <exception cref="InvalidOperationException">No transform is pushed.</exception>
    public void PopTransform()
    {
        (_transforms ??= new()).Pop();
        _inner.PopTransform();
    }

    public void FillRectangle(double x, double y, double width, double height, DeviceColor color)
    {
        Add(x, y, width, height);
        _inner.FillRectangle(x, y, width, height, color);
    }

    /// <summary>Counts the bounding box of the path's points, through the transforms (P3.19 plan, ruling 4).</summary>
    public void FillPath(VectorPath path, DeviceColor color)
    {
        ArgumentNullException.ThrowIfNull(path);
        var (left, top, right, bottom) = (double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity);
        var commands = path.Commands;
        for (var i = 0; i < commands.Count; i++)
        {
            var command = commands[i];
            if (command.Kind == PathCommandKind.Close)
            {
                continue;
            }

            Include(command.X1, command.Y1);
            if (command.Kind == PathCommandKind.CurveTo)
            {
                Include(command.X2, command.Y2);
                Include(command.X3, command.Y3);
            }
        }

        if (left <= right)
        {
            Add(left, top, right - left, bottom - top);
        }

        _inner.FillPath(path, color);

        // Indexed, and with no array of points, so counting a path allocates nothing (P3.19 review, minor 6).
        void Include(double x, double y) =>
            (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x), Math.Max(bottom, y));
    }

    /// <summary>Passes the clip on, and leaves the bounds alone, as a link's area isn't clipped either (spec DC-01).</summary>
    public void PushClip(VectorPath path) => _inner.PushClip(path);

    public void PopClip() => _inner.PopClip();

    /// <remarks>Passes on, and leaves the bounds alone: a shadow takes no space (spec DC-02).</remarks>
    public void DrawShadow(ShadowShape shape, DeviceColor color, double opacity) => _inner.DrawShadow(shape, color, opacity);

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

    public void AddDestination(string name, double x, double y, double width, double height) =>
        _inner.AddDestination(name, x, y, width, height);

    /// <summary>Passes the labels on, as they label pages, not an area.</summary>
    public void LabelPages(NumberFormat format, int start) => _inner.LabelPages(format, start);

    /// <summary>Holds the heading until <see cref="Flush"/>.</summary>
    public void AddHeading(string title, int level, string? section, double x, double y, double width, double height, Transform transform)
    {
        ArgumentNullException.ThrowIfNull(title);
        _headings.Add(Untransformed(transform)
            ? (title, level, section, _x + x, _y + y, width, height, Transform.Identity)
            : (title, level, section, x, y, width, height, TransformStack.Through(_transforms, transform, _x, _y)));
    }

    /// <summary>Holds the area until <see cref="Flush"/>, and counts it in the box.</summary>
    public void AddLink(double x, double y, double width, double height, LinkTarget target, Transform transform)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (width > 0 && height > 0)
        {
            Add(x, y, width, height, transform);
            _links.Add(Untransformed(transform)
                ? (_x + x, _y + y, width, height, target, Transform.Identity)
                : (x, y, width, height, target, TransformStack.Through(_transforms, transform, _x, _y)));
        }
    }

    /// <summary>Writes the held link areas and headings to the canvas it wraps, which must be back where this one started.</summary>
    public void Flush()
    {
        foreach (var (x, y, width, height, target, transform) in _links)
        {
            _inner.AddLink(x, y, width, height, target, transform);
        }

        foreach (var (title, level, section, x, y, width, height, transform) in _headings)
        {
            _inner.AddHeading(title, level, section, x, y, width, height, transform);
        }

        _links.Clear();
        _headings.Clear();
    }

    // Whether an area or edge added now, through its own transform, lands where the offsets alone put it.
    private bool Untransformed(Transform transform) => TransformStack.Untransformed(_transforms, transform);

    private void Add(double x, double y, double width, double height) => Add(x, y, width, height, Transform.Identity);

    private void Add(double x, double y, double width, double height, Transform transform)
    {
        if (width <= 0 || height <= 0)
        {
            return;
        }

        if (Untransformed(transform))
        {
            _left = Math.Min(_left, _x + x);
            _top = Math.Min(_top, _y + y);
            _right = Math.Max(_right, _x + x + width);
            _bottom = Math.Max(_bottom, _y + y + height);
            return;
        }

        var map = TransformStack.Through(_transforms, transform, _x, _y);
        Include(map.Apply(x, y));
        Include(map.Apply(x + width, y));
        Include(map.Apply(x + width, y + height));
        Include(map.Apply(x, y + height));
    }

    private void Include((double X, double Y) point)
    {
        _left = Math.Min(_left, point.X);
        _top = Math.Min(_top, point.Y);
        _right = Math.Max(_right, point.X);
        _bottom = Math.Max(_bottom, point.Y);
    }
}
