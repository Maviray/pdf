using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// A row of a table (spec TB-04), named <c>Row r</c>, with each cell named by the column it is in, such as
/// <c>Cell 3</c> (TB-06). It is measured at the width of the whole table, and lays its cells out as a Row lays out its
/// items (L-06):
/// <list type="bullet">
/// <item>Each cell is measured at its column's width. The row is <see cref="Fit.None"/> if any unfinished cell is, and
/// <see cref="Fit.Partial"/> if any is.</item>
/// <item>Its height is the tallest unfinished cell's, and every unfinished cell is drawn at it, so backgrounds and
/// borders line up. A cell that finished on an earlier page draws nothing, and its height doesn't count.</item>
/// <item>It is as wide as all its columns. A column without a cell draws nothing.</item>
/// </list>
/// </summary>
internal sealed class TableRow : Element
{
    private readonly TableColumns _columns;
    private readonly int[] _cellColumns;
    private readonly Slot[] _cells;
    private readonly bool[] _finished;

    /// <param name="number">The row's number in its grid, from 1.</param>
    /// <param name="columns">The table's columns.</param>
    /// <param name="cells">The row's cells, each with the column it is in, from 0.</param>
    public TableRow(int number, TableColumns columns, IEnumerable<(int Column, Element Content)> cells)
        : base($"Row {number}")
    {
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(cells);
        _columns = columns;
        var list = cells.ToArray();
        _cellColumns = new int[list.Length];
        _cells = new Slot[list.Length];
        for (var i = 0; i < list.Length; i++)
        {
            var (column, content) = list[i];
            ArgumentOutOfRangeException.ThrowIfNegative(column, nameof(cells));
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(column, columns.Count, nameof(cells));
            _cellColumns[i] = column;
            _cells[i] = Adopt(new Slot($"Cell {column + 1}", content));
        }

        _finished = new bool[list.Length];
    }

    public override bool ShowsPageCount => _cells.Any(cell => cell.ShowsPageCount);

    public override Measurement Measure(Size available, PageContext page)
    {
        var widths = _columns.Widths(available.Width);
        var height = 0.0;
        Measurement? split = null;
        for (var i = 0; i < _cells.Length; i++)
        {
            if (_finished[i])
            {
                continue;
            }

            var measurement = _cells[i].Measure(new Size(widths[_cellColumns[i]], available.Height), page);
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

        var size = new Size(widths.Sum(), height);
        return split is { } partial ? partial.WithSize(size) : Measurement.Full(size, this);
    }

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        var widths = _columns.Widths(available.Width);
        var height = 0.0;
        for (var i = 0; i < _cells.Length; i++)
        {
            if (!_finished[i])
            {
                height = Math.Max(height, _cells[i].Measure(new Size(widths[_cellColumns[i]], available.Height), page).Size.Height);
            }
        }

        var advanced = false;
        for (var i = 0; i < _cells.Length; i++)
        {
            if (_finished[i])
            {
                continue;
            }

            // The cell is drawn at the row's height, so whether it finishes is decided at that height.
            var column = _cellColumns[i];
            var space = new Size(widths[column], height);
            var fit = _cells[i].Measure(space, page).Fit;
            canvas.PushOffset(Left(widths, column), 0);
            advanced |= _cells[i].Draw(space, canvas, page);
            canvas.PopOffset();
            if (fit == Fit.Full)
            {
                _finished[i] = true;
                advanced = true;
            }
        }

        return advanced || Array.TrueForAll(_finished, finished => finished);
    }

    public override void Reset()
    {
        Array.Clear(_finished);
        foreach (var cell in _cells)
        {
            cell.Reset();
        }
    }

    /// <summary>
    /// Raises each cell's column in <paramref name="needs"/> to the width the cell measures at an infinite width and
    /// <paramref name="height"/>, which the table makes larger than any page. A cell that fits nothing even there has no
    /// size, and doesn't count.
    /// </summary>
    public void AddNeeds(double[] needs, double height, PageContext page)
    {
        ArgumentNullException.ThrowIfNull(needs);
        for (var i = 0; i < _cells.Length; i++)
        {
            var measurement = _cells[i].Measure(new Size(double.PositiveInfinity, height), page);
            if (measurement.Fit != Fit.None)
            {
                needs[_cellColumns[i]] = Math.Max(needs[_cellColumns[i]], measurement.Size.Width);
            }
        }
    }

    /// <summary>The x of <paramref name="column"/>: the widths of the columns left of it.</summary>
    private static double Left(double[] widths, int column)
    {
        var x = 0.0;
        for (var i = 0; i < column; i++)
        {
            x += widths[i];
        }

        return x;
    }
}
