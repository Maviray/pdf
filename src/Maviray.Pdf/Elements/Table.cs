using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// A table (spec TB-01 to TB-06): columns of fixed and flexible widths, and cells in reading order, each in the first
/// free place after the one before it, spanning columns and rows (TB-03).
/// <list type="bullet">
/// <item>The widths are resolved as a Row's are, without spacing (TB-02). Fixed columns wider than the space throw.</item>
/// <item>At an infinite width, each flexible column needs the width of its widest cell, measured at an infinite width
/// and a height no page has, and the table reports the narrowest width at which every one gets it. Every cell counts,
/// wherever the table is on its page (P2.6 review).</item>
/// <item>Rows follow one another without spacing, each as tall as its tallest cell that starts and ends in it. A cell
/// that spans rows grows the last of them by what it needs more (TB-04).</item>
/// <item>From its cursor, at a band, bands follow while each fits fully. A band that doesn't fit moves to the next page
/// whole, and the table is <see cref="Fit.Partial"/>. The first band on a page splits inside instead if it is one row,
/// and its cells continue on the next page as a Row's items do. When it can place nothing, or is several rows, the
/// table is <see cref="Fit.None"/> (TB-05).</item>
/// <item>After its first draw it keeps the width it was drawn at, and reports it at an infinite width, so its columns
/// stay where they were on later pages (P2.6 plan, ruling 3).</item>
/// <item>A table without cells is <see cref="Fit.Full"/>, with no size, whatever its columns.</item>
/// </list>
/// </summary>
internal sealed class Table : Element
{
    /// <summary>
    /// The height cells are measured at for their widths: more than any page has. At the height left on a page, a cell
    /// that doesn't fit there wouldn't count, and a Row draws its Auto items at a smaller height than it measures them at,
    /// so the widths would depend on where the table is (P2.6 review).
    /// </summary>
    private const double NeedsHeight = 1e9;

    private readonly TableColumns _columns;
    private readonly TableGrid _body;
    private int _cursor;
    private double? _drawnWidth;

    /// <param name="columns">The columns, from left to right.</param>
    /// <param name="cells">The cells, in reading order.</param>
    public Table(IEnumerable<TableColumn> columns, IEnumerable<TableCell> cells)
        : base("Table")
    {
        ArgumentNullException.ThrowIfNull(cells);
        _columns = new TableColumns(columns);
        _body = new TableGrid(_columns, [.. cells], Adopt<TableRow>);
    }

    public override bool ShowsPageCount => _body.ShowsPageCount;

    public override Measurement Measure(Size available, PageContext page) => Run(available, page, null, out _);

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        _ = Run(available, page, canvas, out var advanced);
        return advanced || _cursor == _body.Bands.Count;
    }

    public override void Reset()
    {
        _cursor = 0;
        _drawnWidth = null;
        _body.Reset();
    }

    /// <summary>
    /// The one loop that both measures and, with a <paramref name="canvas"/>, draws, so the two add up the same heights
    /// in the same order, as Column's does. Drawing moves the cursor past the rows that finished.
    /// </summary>
    /// <exception cref="LayoutException">The fixed columns need more than the width.</exception>
    private Measurement Run(Size available, PageContext page, ICanvas? canvas, out bool advanced)
    {
        advanced = false;
        if (_body.Rows.Count == 0)
        {
            // It takes no space, so its columns can't be too wide, and it fits wherever an Auto item puts it.
            advanced = true;
            return Measurement.Full(default, this);
        }

        var width = double.IsPositiveInfinity(available.Width)
            ? _drawnWidth ?? _columns.NeededWidth(Needs(page))
            : available.Width;
        if (!LayoutTolerance.Fits(_columns.FixedWidth, width))
        {
            throw LayoutErrors.Error(
                page,
                this,
                $"its fixed columns need {LayoutErrors.Length(_columns.FixedWidth)}, and the space is {LayoutErrors.Length(width)}.",
                available);
        }

        var widths = _columns.Widths(width);
        var total = widths.Sum();
        var heights = new double[_body.Rows.Count];
        var bands = _body.Bands;
        var height = 0.0;
        var i = _cursor;
        Measurement result;
        while (true)
        {
            if (i == bands.Count)
            {
                result = Measurement.Full(new Size(total, height), this);
                break;
            }

            var band = bands[i];
            var space = new Size(width, Math.Max(0, available.Height - height));
            var single = band.First == band.Last;
            var measurement = single ? _body.Rows[band.First].Measure(space, page) : _body.Measure(band, widths, space, page, heights);
            if (measurement.Fit != Fit.Full && i > _cursor)
            {
                // A band that doesn't fit after others moves to the next page whole.
                result = Measurement.Partial(new Size(total, height), this, available);
                break;
            }

            if (!single && measurement.Fit != Fit.Full)
            {
                // Rows that a row span holds together never split.
                result = measurement.Fit == Fit.None ? measurement : Measurement.None(_body.Rows[band.First], space);
                break;
            }

            if (measurement.Fit == Fit.None)
            {
                result = measurement;
                break;
            }

            if (canvas is not null)
            {
                canvas.PushOffset(0, height);
                advanced |= single
                    ? _body.Rows[band.First].Draw(new Size(width, measurement.Size.Height), canvas, page)
                    : _body.Draw(band, widths, heights, canvas, page);
                canvas.PopOffset();
            }

            height += measurement.Size.Height;
            if (measurement.Fit == Fit.Partial)
            {
                // The first row on the page splits inside, and continues on the next.
                result = measurement.WithSize(new Size(total, height));
                break;
            }

            i++;
        }

        if (canvas is not null)
        {
            _drawnWidth ??= width;
            if (i > _cursor)
            {
                _cursor = i;
                advanced = true;
            }
        }

        return result;
    }

    /// <summary>Each column's need at an infinite width: the width of its widest cell there, at <see cref="NeedsHeight"/>.</summary>
    private double[] Needs(PageContext page)
    {
        var needs = new double[_columns.Count];
        _body.AddNeeds(needs, NeedsHeight, page);
        return needs;
    }
}
