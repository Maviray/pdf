using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Text;

namespace Maviray.Pdf.Elements;

/// <summary>
/// Items left to right, as words are set in a line (spec FL-02), named <c>Item n</c> from 1 in paths (L-05).
/// <list type="bullet">
/// <item>Each item is measured as an inline element is (IE-01; P3.22 plan, ruling 2), with an unbounded height, and must
/// fit in full: one that doesn't throws, naming its path.</item>
/// <item>A line takes items while they fit the width, and always its first. Spacing goes between two items that both
/// take width, so an item with no width, such as an empty or a hidden one, takes none (ruling 5). A line is as tall as
/// its tallest item. Spacing goes between two lines that both take height, so a line with no height, such as one of
/// hidden items, takes none, and stands at the end of the line before, as an item with no height in a
/// <see cref="Column"/> does.</item>
/// <item>A line is whole: one that doesn't fit the height ends the part, and moves to the next page, with no spacing
/// above it there. The wrap is <see cref="Fit.None"/> only when its first remaining line doesn't fit.</item>
/// <item>Its width is the available width when that is bounded, and otherwise its widest line's: at an unbounded width
/// every item stands on one line (ruling 6).</item>
/// </list>
/// </summary>
internal sealed class Wrap : Element
{
    private readonly Slot[] _items;
    private readonly double _horizontal;
    private readonly double _vertical;
    private readonly TextAlignment _alignment;
    private readonly VerticalAlignment _itemAlignment;

    // The items' measured sizes, from the cursor on, as the current run found them. A scratch buffer: a run fills it
    // before it reads it, so measuring leaves nothing behind that a later run sees.
    private readonly Size[] _sizes;
    private int _cursor;

    /// <param name="items">The items, in order.</param>
    /// <param name="horizontal">The space in points between two items in a line, zero or more and finite.</param>
    /// <param name="vertical">The space in points between two lines on one page, zero or more and finite.</param>
    /// <param name="alignment">Where each line stands in the width: <see cref="TextAlignment.Justify"/> spreads each
    /// line but the wrap's last.</param>
    /// <param name="itemAlignment">Where each item stands in its line's height.</param>
    public Wrap(
        IEnumerable<Element> items,
        double horizontal,
        double vertical,
        TextAlignment alignment,
        VerticalAlignment itemAlignment)
        : base("Wrap")
    {
        ArgumentNullException.ThrowIfNull(items);
        _horizontal = Spacing(horizontal, nameof(horizontal));
        _vertical = Spacing(vertical, nameof(vertical));
        _alignment = alignment;
        _itemAlignment = itemAlignment;
        _items = [.. items.Select((item, i) => Adopt(new Slot($"Item {i + 1}", item)))];
        _sizes = new Size[_items.Length];
    }

    public override bool ShowsPageCount => _items.Any(item => item.ShowsPageCount);

    public override Measurement Measure(Size available, PageContext page) => Run(available, page, null, out _);

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        _ = Run(available, page, canvas, out var advanced);
        return advanced || _cursor == _items.Length;
    }

    public override void Reset()
    {
        _cursor = 0;
        foreach (var item in _items)
        {
            item.Reset();
        }
    }

    private static double Spacing(double spacing, string name) =>
        double.IsFinite(spacing) && spacing >= 0
            ? spacing
            : throw new ArgumentOutOfRangeException(name, spacing, "The spacing must be zero or more, and finite.");

    /// <summary>
    /// The one loop that both measures and, with a <paramref name="canvas"/>, draws, line by line from the cursor, so
    /// the two add up the same lengths (ruling 3). Drawing moves the cursor past each line it draws. Drawn in another
    /// size than it was measured in, the wrap sets its lines again in that size (ruling 7).
    /// </summary>
    private Measurement Run(Size available, PageContext page, ICanvas? canvas, out bool advanced)
    {
        advanced = false;
        var bounded = double.IsFinite(available.Width);
        var widest = 0.0;
        var height = 0.0;
        var lines = 0;
        var tookHeight = false;
        var measured = _cursor;
        var start = _cursor;
        while (start < _items.Length)
        {
            var end = start;
            var lineWidth = 0.0;
            var lineHeight = 0.0;
            var takingWidth = 0;
            while (end < _items.Length)
            {
                if (end == measured)
                {
                    _sizes[measured++] = MeasureItem(_items[end], available.Width, page);
                }

                var size = _sizes[end];
                var gap = size.Width > 0 && takingWidth > 0 ? _horizontal : 0;
                if (end > start && !LayoutTolerance.Fits(lineWidth + gap + size.Width, available.Width))
                {
                    break;
                }

                lineWidth += gap + size.Width;
                lineHeight = Math.Max(lineHeight, size.Height);
                takingWidth += size.Width > 0 ? 1 : 0;
                end++;
            }

            var top = tookHeight && lineHeight > 0 ? height + _vertical : height;
            if (!LayoutTolerance.Fits(top + lineHeight, available.Height))
            {
                return lines == 0
                    ? Measurement.None(this, available, new Size(bounded ? available.Width : lineWidth, lineHeight))
                    : Measurement.Partial(new Size(bounded ? available.Width : widest, height), this, available);
            }

            if (canvas is not null)
            {
                var line = new Line(start, end, lineWidth, lineHeight, takingWidth, top);
                DrawLine(line, bounded ? available.Width : lineWidth, canvas, page);
                _cursor = end;
                advanced = true;
            }

            widest = Math.Max(widest, lineWidth);
            height = top + lineHeight;
            tookHeight |= lineHeight > 0;
            lines++;
            start = end;
        }

        return Measurement.Full(new Size(bounded ? available.Width : widest, height), this);
    }

    /// <summary>
    /// Draws a line's items at their places (ruling 4): the line at its alignment in <paramref name="width"/>, and each
    /// item at its alignment in the line's height, at its measured size. <see cref="TextAlignment.Justify"/> spreads the
    /// spare width between the items that take width, except on the wrap's last line and on a line with fewer than two
    /// such items, which stand as <see cref="TextAlignment.Left"/>.
    /// </summary>
    private void DrawLine(Line line, double width, ICanvas canvas, PageContext page)
    {
        var spare = Math.Max(0, width - line.Width);
        var justify = _alignment == TextAlignment.Justify && line.End < _items.Length && line.TakingWidth > 1;
        var extra = justify ? spare / (line.TakingWidth - 1) : 0;
        var x = _alignment switch
        {
            TextAlignment.Center => spare / 2,
            TextAlignment.Right => spare,
            _ => 0,
        };
        var tookWidth = false;
        for (var k = line.Start; k < line.End; k++)
        {
            var size = _sizes[k];
            if (size.Width > 0)
            {
                x += tookWidth ? _horizontal + extra : 0;
                tookWidth = true;
            }

            var y = _itemAlignment switch
            {
                VerticalAlignment.Middle => (line.Height - size.Height) / 2,
                VerticalAlignment.Bottom => line.Height - size.Height,
                _ => 0,
            };
            canvas.PushOffset(x, line.Top + y);
            InlineSizing.Draw(_items[k], size, canvas, page);
            canvas.PopOffset();
            x += size.Width;
        }
    }

    /// <summary>
    /// An item's size, measured as an inline element is. One that doesn't fit in full throws (ruling 2).
    /// </summary>
    private static Size MeasureItem(Slot item, double width, PageContext page)
    {
        var measurement = InlineSizing.Measure(item, width, width, page);
        if (measurement.Fit != Fit.Full)
        {
            throw LayoutErrors.TooNarrow(
                page,
                measurement.Source,
                measurement.WidthReason ?? $"an item of a wrap must fit in full, because it is set in a line whole. The space is {LayoutErrors.Size(measurement.Space)}{LayoutErrors.Needs(measurement)}.",
                measurement.Space);
        }

        return measurement.Size;
    }

    /// <summary>
    /// A line: its items from <see cref="Start"/> to before <see cref="End"/>, its width with the spacing, its height,
    /// the number of its items that take width, and its top.
    /// </summary>
    private readonly record struct Line(int Start, int End, double Width, double Height, int TakingWidth, double Top);
}
