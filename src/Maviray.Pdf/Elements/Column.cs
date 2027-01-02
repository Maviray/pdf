using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// Items one below the other (spec L-06), each at the full width, named <c>Item n</c> from 1 in paths (L-05).
/// <list type="bullet">
/// <item>It measures its items in order from its cursor and stops at the first that is <see cref="Fit.Partial"/> or
/// <see cref="Fit.None"/>. It is <see cref="Fit.None"/> only when its first remaining item is.</item>
/// <item>Spacing goes between two items that both take height on the page. An item with no height, such as a page
/// break's second part, takes none, so no gap opens at the top of a page (P1.10 plan, ruling 2).</item>
/// <item>Its width is the widest item's. Each item is drawn at the full width and its own measured height, and a
/// finished item never draws again.</item>
/// <item>An alignment and a Row's <c>Auto</c> item ask it in the whole space first, and then in one as wide as its items
/// on the page. There, an item that is wider can throw. Where the column stopped at or above that item in the whole space,
/// the item moves on to the next page (#278). So does one that holds a turned element that is too narrow there and wasn't
/// reached in the whole space (#288). Otherwise a box above that element, small enough to fit there, would stay.</item>
/// </list>
/// A list is a column of items with markers, under a name of its own (LS-01).
/// </summary>
internal class Column : Element
{
    private readonly Element[] _items;
    private readonly double _spacing;
    private int _cursor;

    /// <summary>
    /// The item the column stopped at when it was last asked in the whole space, one past the last where all fit, and whether
    /// a turned element in it was too narrow, with that space and its page. Null where nothing fit, and once the column is
    /// drawn.
    /// </summary>
    private (int Item, bool HasNarrowTurn, Size Space, PageContext Page)? _stop;

    /// <summary>The height in which the column last said that it fits in full, and the page. Null once it is drawn.</summary>
    private (double Height, PageContext Page)? _fits;

    /// <summary>Whether the item that is being measured moves on whole if something in it throws.</summary>
    private bool _movesItemOn;

    /// <summary>Whether the item that was measured last holds a turned element that is too narrow.</summary>
    private bool _hasNarrowTurn;

    /// <param name="items">The items, in order.</param>
    /// <param name="spacing">The space in points between two items on one page, zero or more and finite.</param>
    public Column(IEnumerable<Element> items, double spacing)
        : this("Column", Slots(items), spacing)
    {
    }

    /// <summary>A column under another name, whose items name themselves.</summary>
    protected Column(string name, IEnumerable<Element> items, double spacing)
        : base(name)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (!double.IsFinite(spacing) || spacing < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(spacing), spacing, "The spacing must be zero or more, and finite.");
        }

        _spacing = spacing;
        _items = [.. items.Select(Adopt)];
    }

    public override bool ShowsPageCount => _items.Any(item => item.ShowsPageCount);

    public override Measurement Measure(Size available, PageContext page) => Run(Space(available, page), page, null, out _);

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        _ = Run(Space(available, page), page, canvas, out var advanced);
        return advanced || _cursor == _items.Length;
    }

    public override void Reset()
    {
        _cursor = 0;
        Forget();
        foreach (var item in _items)
        {
            item.Reset();
        }
    }

    /// <summary>
    /// Tells the column that a turned element in the item it is measuring is too narrow. Returns whether the item moves on
    /// whole for it, and the element must throw. Anywhere else, the element says that it doesn't fit (#288).
    /// </summary>
    internal bool MovesOnFor()
    {
        _hasNarrowTurn = true;
        return _movesItemOn;
    }

    /// <summary>The name in paths of the item at <paramref name="index"/>, from 0: <c>Item n</c>, from 1.</summary>
    internal static string ItemName(int index) => $"Item {index + 1}";

    private static IEnumerable<Element> Slots(IEnumerable<Element> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return items.Select((item, i) => new Slot(ItemName(i), item));
    }

    private Size Space(Size available, PageContext page) =>
        OwnHeights.Space(this, available, page, static (column, space, on) => column.Run(space, on, null, out _));

    /// <summary>
    /// The one loop that both measures and, with a <paramref name="canvas"/>, draws, so the two add up the same lengths
    /// in the same order (P1.10 review). Drawing moves the cursor past the items that finished.
    /// </summary>
    private Measurement Run(Size available, PageContext page, ICanvas? canvas, out bool advanced)
    {
        advanced = false;
        var width = 0.0;
        var height = 0.0;
        var tookHeight = false;
        var i = _cursor;
        Measurement result;
        while (true)
        {
            if (i == _items.Length)
            {
                result = Measurement.Full(new Size(width, height), this);
                break;
            }

            var top = tookHeight ? height + _spacing : height;
            var item = _items[i];
            var movesOn = i > _cursor && MovesOn(i, available, page);
            Measurement measurement;
            try
            {
                _hasNarrowTurn = false;
                _movesItemOn = movesOn && !(_stop is { HasNarrowTurn: true } stop && stop.Item == i);
                measurement = item.Measure(Below(available, top), page);
            }
            catch (LayoutException) when (movesOn)
            {
                result = Measurement.Partial(new Size(width, height), this, available);
                break;
            }
            finally
            {
                _movesItemOn = false;
            }

            if (measurement.Fit == Fit.None)
            {
                result = i == _cursor ? measurement : Measurement.Partial(new Size(width, height), this, available);
                break;
            }

            var takesHeight = measurement.Size.Height > 0;
            var itemTop = takesHeight ? top : height;
            if (canvas is not null)
            {
                canvas.PushOffset(0, itemTop);
                advanced |= item.Draw(new Size(available.Width, measurement.Size.Height), canvas, page);
                canvas.PopOffset();
            }

            width = Math.Max(width, measurement.Size.Width);
            if (takesHeight)
            {
                height = itemTop + measurement.Size.Height;
                tookHeight = true;
            }

            if (measurement.Fit == Fit.Partial)
            {
                result = measurement.WithSize(new Size(width, height));
                break;
            }

            i++;
        }

        if (canvas is null)
        {
            Remember(result, i, available, page);
            return result;
        }

        Forget();
        if (i > _cursor)
        {
            _cursor = i;
            advanced = true;
        }

        return result;
    }

    /// <summary>
    /// Whether <paramref name="item"/>, which throws in the narrower <paramref name="space"/>, may move on: in the whole
    /// space, the column stopped at or above it. Not where the column has said that it fits in full in this height. Its
    /// parent counts on that, and the item would be lost.
    /// </summary>
    private bool MovesOn(int item, Size space, PageContext page) =>
        IsNarrower(space, page) && _stop?.Item <= item
        && !(_fits is { } fits && fits.Page == page && LayoutTolerance.Fits(fits.Height, space.Height));

    /// <summary>Whether <paramref name="space"/> is a narrower part of the whole space on the same page.</summary>
    private bool IsNarrower(Size space, PageContext page) =>
        _stop is { } stop && stop.Page == page
        && space.Width < stop.Space.Width && LayoutTolerance.Fits(space.Height, stop.Space.Height);

    private void Remember(Measurement answer, int item, Size space, PageContext page)
    {
        if (answer.Fit == Fit.Full)
        {
            _fits = (answer.Size.Height, page);
        }

        if (!IsNarrower(space, page))
        {
            _stop = answer.Fit == Fit.None ? null : (item, _hasNarrowTurn, space, page);
        }
    }

    private void Forget()
    {
        _stop = null;
        _fits = null;
    }

    /// <summary>The space left below <paramref name="used"/> points, never below 0.</summary>
    private static Size Below(Size available, double used) => new(available.Width, Math.Max(0, available.Height - used));
}
