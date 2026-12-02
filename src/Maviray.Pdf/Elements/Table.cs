using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// A table (spec TB-01 to TB-06): columns of fixed and flexible widths, and cells in reading order, each in the next
/// place of a row, from left to right.
/// <list type="bullet">
/// <item>The widths are resolved as a Row's are, without spacing (TB-02). Fixed columns wider than the space throw.</item>
/// <item>At an infinite width, each flexible column needs the width of its widest cell, measured at an infinite width,
/// and the table reports the narrowest width at which every one gets it.</item>
/// <item>Rows follow one another without spacing, each as tall as its tallest cell (TB-04).</item>
/// <item>A table without cells is <see cref="Fit.Full"/>, with no size.</item>
/// </list>
/// </summary>
internal sealed class Table : Element
{
    private readonly TableColumns _columns;
    private readonly TableRow[] _rows;

    /// <param name="columns">The columns, from left to right.</param>
    /// <param name="cells">The cells, in reading order.</param>
    public Table(IEnumerable<TableColumn> columns, IEnumerable<Element> cells)
        : base("Table")
    {
        ArgumentNullException.ThrowIfNull(cells);
        _columns = new TableColumns(columns);
        var count = _columns.Count;
        _rows = [.. cells
            .Select((cell, k) => (Row: k / count, Column: k % count, Content: cell))
            .GroupBy(cell => cell.Row)
            .Select(row => Adopt(new TableRow(row.Key + 1, _columns, row.Select(cell => (cell.Column, cell.Content)))))];
    }

    public override bool ShowsPageCount => _rows.Any(row => row.ShowsPageCount);

    public override Measurement Measure(Size available, PageContext page) => Run(available, page, null, out _);

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        _ = Run(available, page, canvas, out var advanced);
        return advanced;
    }

    public override void Reset()
    {
        foreach (var row in _rows)
        {
            row.Reset();
        }
    }

    /// <summary>
    /// The one loop that both measures and, with a <paramref name="canvas"/>, draws, so the two add up the same heights
    /// in the same order, as Column's does.
    /// </summary>
    /// <exception cref="LayoutException">The fixed columns need more than the width.</exception>
    private Measurement Run(Size available, PageContext page, ICanvas? canvas, out bool advanced)
    {
        advanced = false;
        var width = double.IsPositiveInfinity(available.Width) ? _columns.NeededWidth(Needs(available.Height, page)) : available.Width;
        if (!LayoutTolerance.Fits(_columns.FixedWidth, width))
        {
            throw LayoutErrors.Error(
                page,
                this,
                $"its fixed columns need {LayoutErrors.Length(_columns.FixedWidth)}, and the space is {LayoutErrors.Length(width)}.",
                available);
        }

        if (_rows.Length == 0)
        {
            advanced = true;
            return Measurement.Full(default, this);
        }

        var total = _columns.Widths(width).Sum();
        var height = 0.0;
        foreach (var row in _rows)
        {
            var measurement = row.Measure(new Size(width, Math.Max(0, available.Height - height)), page);
            if (measurement.Fit != Fit.Full)
            {
                return measurement;
            }

            if (canvas is not null)
            {
                canvas.PushOffset(0, height);
                advanced |= row.Draw(new Size(width, measurement.Size.Height), canvas, page);
                canvas.PopOffset();
            }

            height += measurement.Size.Height;
        }

        return Measurement.Full(new Size(total, height), this);
    }

    /// <summary>Each column's need at an infinite width: the width of its widest cell there.</summary>
    private double[] Needs(double height, PageContext page)
    {
        var needs = new double[_columns.Count];
        foreach (var row in _rows)
        {
            row.AddNeeds(needs, height, page);
        }

        return needs;
    }
}
