using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// An item of a list (spec LS-01): its content, moved in by the list's indent, with a marker at its top left, a Text
/// element named <c>Marker</c> in paths.
/// <list type="bullet">
/// <item>The marker is drawn with the first part of the content that takes height, and the item is at least as high as a
/// marker there. A part that takes none, such as the first of a page break, waits for the next.</item>
/// <item>Content that takes no height at all has no marker and no size, so the column opens no gap for it, and the next
/// item gets its number.</item>
/// <item>Where a marker doesn't fit, the item is <see cref="Fit.None"/>, whatever its content is.</item>
/// </list>
/// </summary>
internal sealed class ListItem : Element
{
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
        var indent = _markers.Indent(page);
        var fits = LayoutTolerance.Fits(indent, available.Width);

        // Content that takes no height needs no indent, so it is asked first, at any width.
        var content = _content.Measure(fits ? Inner(available, indent) : new Size(double.PositiveInfinity, available.Height), page);
        if (content.Fit != Fit.None && content.Size.Height <= 0)
        {
            return content.Fit == Fit.Full ? Measurement.Full(default, this) : content.WithSize(default);
        }

        if (!fits)
        {
            throw LayoutErrors.Error(page, this, $"its content is indented by {LayoutErrors.Length(indent)}, and the space is {LayoutErrors.Length(available.Width)} wide.", available);
        }

        if (content.Fit == Fit.None)
        {
            return content;
        }

        var size = new Size(indent + content.Size.Width, content.Size.Height);
        if (!_marked)
        {
            var height = _markers.Height(page);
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

        var indent = _markers.Indent(page);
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

    private void DrawMarker(Size available, ICanvas canvas, PageContext page)
    {
        var text = _markers.Next(this, available, page);
        if (_marker is null || !string.Equals(_text, text, StringComparison.Ordinal))
        {
            _marker = _markers.Element(text);
            _text = text;
            _ = Adopt(new Slot("Marker", _marker));
        }

        var layout = _marker.LayoutAt(new Size(double.PositiveInfinity, 0), page);
        canvas.PushOffset(_markers.Left(layout.Width, page), 0);
        _ = _marker.Draw(new Size(layout.Width, layout.Height), canvas, page);
        canvas.PopOffset();
    }

    private static Size Inner(Size available, double indent) => new(Math.Max(0, available.Width - indent), available.Height);
}
