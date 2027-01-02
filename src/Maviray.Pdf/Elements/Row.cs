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
/// <item>A Row that said that it fits in full does so in every space between the size that it took and the one it was asked
/// in, on the same page, and takes no more there than it said. A column, an alignment and another Row draw it in such a space.
/// A box of a ratio can fit in a lower height where it didn't in a higher one, so an auto item can be wider and higher there,
/// and what is below the box have no room. Then the items have the widths that the Row said it fits with. They also have them
/// where a part of the Row fitted, and with the widths it has there nothing does (#289).</item>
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

    /// <summary>Where the row said that it fits since it was last drawn or reset, if its widths depend on the height.</summary>
    private readonly List<Answer> _answers = [];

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

        _answers.Clear();
        var height = 0.0;
        for (var i = 0; i < _items.Length; i++)
        {
            if (!_finished[i])
            {
                height = Math.Max(height, _items[i].Measure(available with { Width = widths[i] }, page).Size.Height);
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
        _answers.Clear();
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

            var measurement = _items[i].Measure(available with { Width = widths[i] }, page);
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

        var size = new Size(Total(widths), HeightFor(widths, widthsHeight, height, available, page));
        Remember(available, size, split is null ? Fit.Full : Fit.Partial, widths, page);
        return split is { } partial ? partial.WithSize(size) : Measurement.Full(size, this);
    }

    /// <summary>
    /// Each item's width in this space, as <see cref="OwnWidths"/> gives them. Where the row said how much of it fits here,
    /// and with them less does, or the row takes more than it said, it is the width that the row said it with (#289).
    /// </summary>
    /// <returns>What <see cref="OwnWidths"/> returns.</returns>
    private Measurement? Widths(Size available, PageContext page, out double[] widths, out double height)
    {
        if (Said(available, available, page) is not { } said)
        {
            return OwnWidths(available, page, out widths, out height);
        }

        var kept = WidthsOf(said, available);
        try
        {
            var none = OwnWidths(available, page, out widths, out height);
            if (none is null && AreThoseOf(said, widths, available))
            {
                // The items are as high as they were. At an infinite width, they can be higher (#280).
                height = Math.Min(height, said.Size.Height);
                return null;
            }

            if ((none is null && IsAsSaid(said, widths, height, available, page)) || FitWith(kept, available, page).Fit > said.Fit)
            {
                return none;
            }
        }
        catch (LayoutException) when (FitWith(kept, available, page).Fit <= said.Fit)
        {
            // The items' own widths need more than the space, and those that the row said don't.
        }

        (widths, height) = (kept, 0);
        return null;
    }

    /// <summary>
    /// Whether as much of the row fits with these widths as it said, and it takes no more than it said if all of it does.
    /// </summary>
    private bool IsAsSaid(Answer said, double[] widths, double widthsHeight, Size available, PageContext page)
    {
        var (fit, height) = FitWith(widths, available, page);
        return fit <= said.Fit
            && (said.Fit == Fit.Partial
                || IsIn(new(Total(widths), HeightFor(widths, widthsHeight, height, available, page)), said.Size));
    }

    /// <summary>
    /// What the row said in a space that holds <paramref name="available"/>, where the size that it took fits in
    /// <paramref name="size"/>: that it fits in full if it said so, and otherwise that a part does. Of several such answers, it
    /// is the lowest, and the narrowest of those. Null if it said nothing there.
    /// </summary>
    private Answer? Said(Size available, Size size, PageContext page)
    {
        Answer? said = null;
        foreach (var answer in _answers)
        {
            if (answer.Page == page && IsIn(available, answer.Space) && IsIn(answer.Size, size)
                && (said is null || (answer.Fit, answer.Size.Height, answer.Size.Width).CompareTo(
                    (said.Fit, said.Size.Height, said.Size.Width)) < 0))
            {
                said = answer;
            }
        }

        return said;
    }

    /// <summary>Whether these widths are those of what the row said. In a bounded width the flex items' follow from the others.</summary>
    private bool AreThoseOf(Answer said, double[] widths, Size available)
    {
        for (var i = 0; i < widths.Length; i++)
        {
            if ((_kinds[i] != RowItemKind.Flex || double.IsPositiveInfinity(available.Width)) && !widths[i].Equals(said.Widths[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The widths of what the row said. In a bounded width, the flex items share what the others leave here.</summary>
    private double[] WidthsOf(Answer said, Size available)
    {
        if (double.IsPositiveInfinity(available.Width))
        {
            return said.Widths;
        }

        var widths = (double[])said.Widths.Clone();
        var used = _spacing * Math.Max(0, _items.Length - 1);
        var weights = 0.0;
        for (var i = 0; i < widths.Length; i++)
        {
            if (_kinds[i] == RowItemKind.Flex)
            {
                weights += _values[i];
            }
            else
            {
                used += widths[i];
            }
        }

        SetFlexWidths(widths, Math.Max(0, available.Width - used), weights);
        return widths;
    }

    /// <summary>Keeps what the row says, if its widths depend on the height, and nothing it said before says as much.</summary>
    private void Remember(Size space, Size size, Fit fit, double[] widths, PageContext page)
    {
        var infinite = double.IsPositiveInfinity(space.Width);
        for (var i = 0; i < _items.Length; i++)
        {
            if (!_finished[i] && (_kinds[i] == RowItemKind.Auto || (infinite && _kinds[i] == RowItemKind.Flex)))
            {
                if (Said(space, size, page) is not { } said || said.Fit > fit)
                {
                    _answers.Add(new(page, space, size, fit, widths));
                }

                return;
            }
        }
    }

    private static bool IsIn(Size size, Size space) =>
        LayoutTolerance.Fits(size.Width, space.Width) && LayoutTolerance.Fits(size.Height, space.Height);

    /// <summary>How much of the items fits with these widths, and how high the tallest is. Where one throws, nothing does.</summary>
    private (Fit Fit, double Height) FitWith(double[] widths, Size available, PageContext page)
    {
        var height = 0.0;
        var fit = Fit.Full;
        try
        {
            for (var i = 0; i < _items.Length && fit != Fit.None; i++)
            {
                if (!_finished[i])
                {
                    var measurement = _items[i].Measure(available with { Width = widths[i] }, page);
                    height = Math.Max(height, measurement.Size.Height);
                    fit = measurement.Fit > fit ? measurement.Fit : fit;
                }
            }
        }
        catch (LayoutException)
        {
            return (Fit.None, height);
        }

        return (fit, height);
    }

    /// <summary>
    /// The height to give for items that are <paramref name="height"/> high: <paramref name="widthsHeight"/>, in which they
    /// were measured for these widths, if they would have others in their own height (#280).
    /// </summary>
    private double HeightFor(double[] widths, double widthsHeight, double height, Size available, PageContext page) =>
        LayoutTolerance.Fits(widthsHeight, height) || HasWidths(widths, available with { Height = height }, page) ? height : widthsHeight;

    /// <summary>Whether the items have these widths in this space too. An item that throws there hasn't.</summary>
    private bool HasWidths(double[] widths, Size space, PageContext page)
    {
        try
        {
            return OwnWidths(space, page, out var there, out _) is null && there.AsSpan().SequenceEqual(widths);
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
    private Measurement? OwnWidths(Size available, PageContext page, out double[] widths, out double height)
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

    /// <summary>What the row said where it fits.</summary>
    /// <param name="Page">The page.</param>
    /// <param name="Space">The space that it was asked in.</param>
    /// <param name="Size">The size that it took.</param>
    /// <param name="Fit">Whether it fits in full, or a part of it does.</param>
    /// <param name="Widths">Each item's width.</param>
    private sealed record Answer(PageContext Page, Size Space, Size Size, Fit Fit, double[] Widths);
}
