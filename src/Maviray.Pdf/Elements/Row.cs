using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// Items side by side (spec L-06), each named by its kind and its position among all the row's items, such as
/// <c>Flex 2</c> (L-05).
/// <list type="bullet">
/// <item>Widths in order: fixed ones, then auto ones (the item measured at an infinite width), then flex shares of
/// what is left, with the spacing between items. An auto item that fits nothing there makes the Row
/// <see cref="Fit.None"/>.</item>
/// <item>At an infinite width, flex items are measured like auto ones, and the Row reports the width at which each
/// flex share is at least its item's own width, so it fits where it says (P1.10 review).</item>
/// <item>Its height is the tallest unfinished item's. It is <see cref="Fit.None"/> if any item is, and
/// <see cref="Fit.Partial"/> if any is.</item>
/// <item>Every unfinished item draws at its width and the row's height. An item that finished on an earlier page
/// draws nothing, and its height doesn't count. An auto item keeps the width it finished at, so the items after it
/// keep their places.</item>
/// <item>An item can be higher at an infinite width than at its own, such as a column whose table needs less width than the
/// text below it. If the auto widths would then be others in the Row's height, the Row is as high as the items are at an
/// infinite width. So it is drawn with the widths it was measured with, and all that it said fits is drawn (#280).</item>
/// <item>An auto item that fills the height, such as a turned picture, is wider in a greater one. On a page whose content
/// keeps its own heights, the items are as wide and as high as in an unbounded height where the Row fits in full only so
/// (#285).</item>
/// </list>
/// </summary>
internal sealed class Row : Element
{
    private readonly RowItemKind[] _kinds;
    private readonly double[] _values;
    private readonly Slot[] _items;
    private readonly bool[] _finished;
    private readonly double[] _finishedWidths;
    private readonly double[] _finishedHeights;
    private readonly double _spacing;

    /// <param name="items">The items, in order.</param>
    /// <param name="spacing">The space in points between two items, zero or more and finite.</param>
    public Row(IEnumerable<RowItem> items, double spacing)
        : base("Row")
    {
        ArgumentNullException.ThrowIfNull(items);
        if (!double.IsFinite(spacing) || spacing < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(spacing), spacing, "The spacing must be zero or more, and finite.");
        }

        var list = items.ToArray();
        _kinds = new RowItemKind[list.Length];
        _values = new double[list.Length];
        _items = new Slot[list.Length];
        for (var i = 0; i < list.Length; i++)
        {
            var (kind, value, element) = list[i];
            if (kind == RowItemKind.Fixed && !(double.IsFinite(value) && value >= 0))
            {
                throw new ArgumentOutOfRangeException(nameof(items), value, "A fixed item's width must be zero or more, and finite.");
            }

            if (kind == RowItemKind.Flex && !(double.IsFinite(value) && value > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(items), value, "A flex item's weight must be positive and finite.");
            }

            _kinds[i] = kind;
            _values[i] = value;
            _items[i] = Adopt(new Slot($"{kind} {i + 1}", element));
        }

        _finished = new bool[list.Length];
        _finishedWidths = new double[list.Length];
        _finishedHeights = new double[list.Length];
        _spacing = spacing;
    }

    public override bool ShowsPageCount => _items.Any(item => item.ShowsPageCount);

    public override Measurement Measure(Size available, PageContext page) => MeasureIn(Space(available, page), page);

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        available = Space(available, page);
        if (Widths(available, page, out var widths, out _) is not null)
        {
            return false;
        }

        var height = 0.0;
        for (var i = 0; i < _items.Length; i++)
        {
            if (!_finished[i])
            {
                height = Math.Max(height, _items[i].Measure(new Size(widths[i], available.Height), page).Size.Height);
            }
        }

        var advanced = false;
        var x = 0.0;
        for (var i = 0; i < _items.Length; i++)
        {
            if (!_finished[i])
            {
                // The item is drawn at the row's height, so whether it finishes is decided at that height.
                var space = new Size(widths[i], height);
                var fit = _items[i].Measure(space, page).Fit;
                canvas.PushOffset(x, 0);
                advanced |= _items[i].Draw(space, canvas, page);
                canvas.PopOffset();
                if (fit == Fit.Full)
                {
                    _finished[i] = true;
                    _finishedWidths[i] = widths[i];
                    _finishedHeights[i] = available.Height;
                    advanced = true;
                }
            }

            x += widths[i] + _spacing;
        }

        return advanced || Array.TrueForAll(_finished, finished => finished);
    }

    public override void Reset()
    {
        Array.Clear(_finished);
        Array.Clear(_finishedWidths);
        Array.Clear(_finishedHeights);
        foreach (var item in _items)
        {
            item.Reset();
        }
    }

    private Size Space(Size available, PageContext page) =>
        OwnHeights.Space(this, available, page, static (row, space, on) => row.MeasureIn(space, on));

    private Measurement MeasureIn(Size available, PageContext page)
    {
        if (Widths(available, page, out var widths, out var widthsHeight) is { } none)
        {
            return none;
        }

        var height = 0.0;
        Measurement? split = null;
        for (var i = 0; i < _items.Length; i++)
        {
            if (_finished[i])
            {
                continue;
            }

            var measurement = _items[i].Measure(new Size(widths[i], available.Height), page);
            if (measurement.Fit == Fit.None)
            {
                return measurement;
            }

            if (measurement.Fit == Fit.Partial)
            {
                split ??= measurement;
            }

            height = Math.Max(height, measurement.Size.Height);
        }

        if (!LayoutTolerance.Fits(widthsHeight, height) && !HasWidths(widths, new Size(available.Width, height), page))
        {
            height = widthsHeight;
        }

        var size = new Size(Total(widths), height);
        return split is { } partial ? partial.WithSize(size) : Measurement.Full(size, this);
    }

    /// <summary>Whether the items have these widths in this space too. An item that throws there hasn't.</summary>
    private bool HasWidths(double[] widths, Size space, PageContext page)
    {
        try
        {
            return Widths(space, page, out var there, out _) is null && there.AsSpan().SequenceEqual(widths);
        }
        catch (LayoutException)
        {
            return false;
        }
    }

    /// <summary>
    /// Each item's width, and the height of the tallest item that was measured at an infinite width for it: in every height
    /// from that one to the available one, the widths are the same. Returns the measurement of an unfinished auto item, or of
    /// an unfinished flex item at an infinite width, that fits nothing in the available height, and null otherwise.
    /// </summary>
    /// <exception cref="LayoutException">The fixed and auto items and the spacing need more than the width.</exception>
    private Measurement? Widths(Size available, PageContext page, out double[] widths, out double height)
    {
        height = 0;
        var infinite = double.IsPositiveInfinity(available.Width);
        widths = new double[_items.Length];
        var used = _spacing * Math.Max(0, _items.Length - 1);
        var weights = 0.0;
        var widthPerWeight = 0.0;
        for (var i = 0; i < _items.Length; i++)
        {
            var kind = _kinds[i];
            if (kind == RowItemKind.Fixed)
            {
                widths[i] = _values[i];
                used += widths[i];
                continue;
            }

            if (kind == RowItemKind.Flex && !infinite)
            {
                weights += _values[i];
                continue;
            }

            if (kind == RowItemKind.Auto && _finished[i])
            {
                widths[i] = _finishedWidths[i];
                used += widths[i];
                continue;
            }

            // A finished flex item has the width it had where it was drawn, whatever the height, and needn't fit.
            var finished = _finished[i];
            var space = new Size(double.PositiveInfinity, finished ? _finishedHeights[i] : available.Height);
            var measurement = _items[i].Measure(space, page);
            if (measurement.Fit == Fit.None && !finished)
            {
                return measurement;
            }

            height = finished ? height : Math.Max(height, measurement.Size.Height);
            if (kind == RowItemKind.Flex)
            {
                weights += _values[i];
                widthPerWeight = Math.Max(widthPerWeight, measurement.Size.Width / _values[i]);
            }
            else
            {
                widths[i] = measurement.Size.Width;
                used += widths[i];
            }
        }

        if (infinite)
        {
            SetFlexWidths(widths, widthPerWeight * weights, weights);
            return null;
        }

        if (!LayoutTolerance.Fits(used, available.Width))
        {
            throw LayoutErrors.TooNarrow(
                page,
                this,
                $"its fixed and auto items and spacing need {LayoutErrors.Length(used)}, and the space is {LayoutErrors.Length(available.Width)}.",
                available);
        }

        SetFlexWidths(widths, Math.Max(0, available.Width - used), weights);
        return null;
    }

    private void SetFlexWidths(double[] widths, double left, double weights)
    {
        for (var i = 0; i < _items.Length; i++)
        {
            if (_kinds[i] == RowItemKind.Flex)
            {
                widths[i] = left * _values[i] / weights;
            }
        }
    }

    private double Total(double[] widths) => widths.Sum() + (_spacing * Math.Max(0, widths.Length - 1));
}
