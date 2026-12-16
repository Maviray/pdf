using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// Newspaper columns (spec FL-01): the child fills <c>count</c> columns side by side, <c>gap</c> apart, one after the
/// other, and goes on in the first column of the next page. Each column is a page to the child, which is measured and
/// drawn in the column's size, so a <c>PageBreak</c> ends a column and a <c>KeepTogether</c> that doesn't fit moves to
/// the next one. The size is the width given and the height of the tallest column. Nothing in the first column is the
/// child's own <see cref="Fit.None"/>, so the engine can relax a keep-together there, or the columns move on whole. Each
/// later column starts empty, as a page does, so what can't be kept together there splits, as at the top of a page
/// (<see cref="Relaxing"/>; #179's review).
/// <para>
/// To say how far the child gets in a page's columns without moving it, <see cref="Measure"/> draws the child through
/// the columns before the last onto a canvas that draws nothing, with a page that records nothing. It then resets the
/// child and replays every column drawn since the last reset, each on the page it was drawn on, to put the child back
/// where it stood. The result is kept for the page and the size (P3.21 plan, rulings 3, 5 and 7). <see cref="Draw"/>
/// keeps nothing from it: it lays each column out again in the size it is drawn in, which under <c>AutoHeight</c> is the
/// tallest column's height (ruling 4).
/// </para>
/// </summary>
internal sealed class Columns : Element
{
    /// <summary>Why columns can't be measured in an unbounded width.</summary>
    internal const string NeedsABoundedWidth = "columns need a bounded width, which a Row's Auto item, an element in a line of text and an item of a wrap don't give.";

    private readonly int _count;
    private readonly double _gap;
    private readonly Element _child;
    private readonly Dictionary<(PageContext Page, Size Available), Measurement> _kept = [];
    private readonly List<(Size Column, PageContext Page)> _drawn = [];

    /// <param name="count">The number of columns, one or more.</param>
    /// <param name="gap">The space between two columns in points, zero or more and finite.</param>
    /// <param name="child">The element that flows through the columns.</param>
    public Columns(int count, double gap, Element child)
        : base("Columns")
    {
        _count = count >= 1 ? count : throw new ArgumentOutOfRangeException(nameof(count), count, "There must be one column or more.");
        _gap = Padding.Length(gap, nameof(gap));
        _child = Adopt(child);
    }

    public override bool ShowsPageCount => _child.ShowsPageCount;

    internal override Element? OnlyChild => _child;

    public override Measurement Measure(Size available, PageContext page)
    {
        ArgumentNullException.ThrowIfNull(page);
        var column = Column(available, page);
        if (_kept.TryGetValue((page, available), out var kept))
        {
            return kept;
        }

        var measurement = column is { } size ? Try(available, size, page) : Measurement.None(this, available);
        _kept[(page, available)] = measurement;
        return measurement;
    }

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(page);
        _kept.Clear();
        if (Column(available, page) is not { } column)
        {
            return false;
        }

        var advanced = false;
        for (var i = 0; i < _count; i++)
        {
            var (measurement, columnPage) = InColumn(i, column, page);
            if (measurement.Fit == Fit.None)
            {
                break;
            }

            canvas.PushOffset(i * (column.Width + _gap), 0);
            advanced |= _child.Draw(column, canvas, columnPage);
            canvas.PopOffset();
            _drawn.Add((column, columnPage.Quiet()));
            if (measurement.Fit == Fit.Full)
            {
                break;
            }
        }

        return advanced;
    }

    public override void Reset()
    {
        _kept.Clear();
        _drawn.Clear();
        _child.Reset();
    }

    /// <summary>A column's size in <paramref name="available"/>, or null where the gaps leave a column no room.</summary>
    /// <exception cref="LayoutException">The width is unbounded.</exception>
    private Size? Column(Size available, PageContext page)
    {
        if (!double.IsFinite(available.Width))
        {
            throw LayoutErrors.Error(page, this, NeedsABoundedWidth, available);
        }

        var width = (available.Width - (_gap * (_count - 1))) / _count;
        return width < -LayoutTolerance.Points ? null : new Size(Math.Max(0, width), available.Height);
    }

    /// <summary>Tries the child in the page's columns, drawing it through each but the last, then puts it back.</summary>
    private Measurement Try(Size available, Size column, PageContext page)
    {
        var tallest = 0d;
        var drew = false;
        try
        {
            for (var i = 0; i < _count; i++)
            {
                var (measurement, columnPage) = InColumn(i, column, page);
                if (measurement.Fit == Fit.None)
                {
                    if (i == 0)
                    {
                        return measurement;
                    }

                    break;
                }

                tallest = Math.Max(tallest, measurement.Size.Height);
                if (measurement.Fit == Fit.Full)
                {
                    return Measurement.Full(new Size(available.Width, tallest), this);
                }

                if (i < _count - 1)
                {
                    _ = _child.Draw(column, NullCanvas.Instance, columnPage.Quiet());
                    drew = true;
                }
            }

            return Measurement.Partial(new Size(available.Width, tallest), this, available);
        }
        finally
        {
            if (drew)
            {
                PutBack();
            }
        }
    }

    /// <summary>
    /// The child's measurement in column <paramref name="index"/>, and the page it is drawn on there. In the first, it is
    /// measured on <paramref name="page"/>; in each later one, which it starts at the top of, it is relaxed as content at
    /// the top of a page is.
    /// </summary>
    private (Measurement Measurement, PageContext Page) InColumn(int index, Size column, PageContext page) =>
        index == 0 ? (_child.Measure(column, page), page) : Relaxing.Measure(_child, column, page);

    /// <summary>Resets the child and replays the columns it was drawn in since the last reset, on their own pages.</summary>
    private void PutBack()
    {
        _child.Reset();
        foreach (var (column, page) in _drawn)
        {
            _ = _child.Measure(column, page);
            _ = _child.Draw(column, NullCanvas.Instance, page);
        }
    }
}
