using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// An item of a list (spec LS-01): its content, moved in by the list's indent, with a marker at its top left, a Text
/// element named <c>Marker</c> in paths.
/// <list type="bullet">
/// <item>The marker is drawn with the first part of the content that takes height, and the item is at least as high as a
/// marker there. A part that takes none, such as the first of a page break, waits for the next.</item>
/// <item>Content that takes no height at all has no marker, so the column opens no gap for it, and the next item gets
/// its number. It keeps a width that it has, and without one it fits at any width.</item>
/// <item>Where a marker or the indent doesn't fit, the item is <see cref="Fit.None"/>, whatever its content is. A list
/// drawn at the size it measured can be narrower than its indent, below an item that has no size.</item>
/// </list>
/// </summary>
internal sealed class ListItem : Element
{
    /// <summary>A width in points that no space has. It is finite, because columns refuse an infinite one.</summary>
    private const double AnyWidth = 1e6;

    private readonly Element _content;
    private readonly ListMarkers _markers;
    private TextElement? _marker;
    private string? _text;
    private bool _marked;

    /// <param name="name">The item's name in paths, <c>Item n</c>.</param>
    /// <param name="content">What it holds.</param>
    /// <param name="markers">The list's markers, which its items share.</param>
    public ListItem(string name, Element content, ListMarkers markers)
        : base(name)
    {
        ArgumentNullException.ThrowIfNull(markers);
        _content = Adopt(content);
        _markers = markers;
    }

    public override bool ShowsPageCount => _content.ShowsPageCount;

    internal override Element? OnlyChild => _content;

    public override Measurement Measure(Size available, PageContext page)
    {
        var indent = _markers.Indent(this, page);
        var fits = LayoutTolerance.Fits(indent, available.Width);

        // Content without a size needs no indent, so it is asked first, at any width.
        var content = _content.Measure(fits ? Inner(available, indent) : new Size(AnyWidth, available.Height), page);
        if (content.Fit != Fit.None && content.Size.Height <= 0 && (fits || content.Size.Width <= 0))
        {
            var flat = content.Size.Width > 0 ? new Size(indent + content.Size.Width, 0) : default;
            return content.Fit == Fit.Full ? Measurement.Full(flat, this) : content.WithSize(flat);
        }

        if (!fits)
        {
            var reason = $"its content is indented by {LayoutErrors.Length(indent)}, and the space is {LayoutErrors.Length(available.Width)} wide.";
            return Measurement.None(this, available, new Size(indent, _markers.Height(this, page)), reason);
        }

        if (content.Fit == Fit.None)
        {
            return content;
        }

        var size = new Size(indent + content.Size.Width, content.Size.Height);
        if (!_marked)
        {
            var height = _markers.Height(this, page);
            size = new Size(size.Width, Math.Max(size.Height, height));
            if (!LayoutTolerance.Fits(height, available.Height))
            {
                return Measurement.None(this, available, size);
            }
        }

        return content.Fit == Fit.Full ? Measurement.Full(size, this) : content.WithSize(size);
    }

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (!_marked && Measure(available, page).Size.Height > 0)
        {
            DrawMarker(available, canvas, page);
            _marked = true;
        }

        var indent = _markers.Indent(this, page);
        canvas.PushOffset(indent, 0);
        var advanced = _content.Draw(Inner(available, indent), canvas, page);
        canvas.PopOffset();
        return advanced;
    }

    public override void Reset()
    {
        _marked = false;
        _marker?.Reset();
        _content.Reset();
    }

    /// <summary>A marker's element, which belongs to this item, so an error in it names its place.</summary>
    internal TextElement Marker(string text)
    {
        var marker = _markers.Element(text);
        _ = Adopt(new Slot("Marker", marker));
        return marker;
    }

    private void DrawMarker(Size available, ICanvas canvas, PageContext page)
    {
        var text = _markers.Next(this, available, page);
        if (_marker is null || !string.Equals(_text, text, StringComparison.Ordinal))
        {
            _marker = Marker(text);
            _text = text;
        }

        var layout = _marker.LayoutAt(new Size(double.PositiveInfinity, 0), page);
        canvas.PushOffset(_markers.Left(layout.Width, this, page), 0);
        _ = _marker.Draw(new Size(layout.Width, layout.Height), canvas, page);
        canvas.PopOffset();
    }

    private static Size Inner(Size available, double indent) => new(Math.Max(0, available.Width - indent), available.Height);
}
