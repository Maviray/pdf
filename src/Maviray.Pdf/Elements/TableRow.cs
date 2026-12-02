using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// A row of a table's grid (spec TB-04), named <c>Row r</c>, holding the cells that start in it, each named by the column
/// it starts in, such as <c>Cell 3</c> (TB-06). It is measured at the width of the whole table.
/// <para>
/// As a band of its own, where no cell spans rows, it lays its cells out as a Row lays out its items (L-06):
/// </para>
/// <list type="bullet">
/// <item>Each cell is measured at the width of its columns. The row is <see cref="Fit.None"/> if any unfinished cell is,
/// and <see cref="Fit.Partial"/> if any is.</item>
/// <item>Its height is the tallest unfinished cell's, and every unfinished cell is drawn at it, so backgrounds and
/// borders line up. A cell that finished on an earlier page draws nothing, and its height doesn't count.</item>
/// <item>It is as wide as all its columns. A place without a cell draws nothing.</item>
/// </list>
/// In a band of several rows, <see cref="TableGrid"/> measures and draws its cells.
/// </summary>
internal sealed class TableRow : Element
{
    private readonly TableColumns _columns;
    private readonly (TablePlace Place, Slot Cell)[] _cells;
    private readonly bool[] _finished;

    /// <param name="number">The row's number in its grid, from 1.</param>
    /// <param name="columns">The table's columns.</param>
    /// <param name="cells">The cells that start in the row, each with its place.</param>
    public TableRow(int number, TableColumns columns, IEnumerable<(TablePlace Place, Element Content)> cells)
        : base($"Row {number}")
    {
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(cells);
        _columns = columns;
        _cells = [.. cells.Select(cell =>
        {
            ArgumentOutOfRangeException.ThrowIfNegative(cell.Place.Column, nameof(cells));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(cell.Place.Column + cell.Place.ColumnSpan, columns.Count, nameof(cells));
            return (cell.Place, Adopt(new Slot($"Cell {cell.Place.Column + 1}", cell.Content)));
        })];
        _finished = new bool[_cells.Length];
    }

    /// <summary>The cells that start in the row, with their places, in reading order.</summary>
    public IReadOnlyList<(TablePlace Place, Slot Cell)> Cells => _cells;

    public override bool ShowsPageCount => _cells.Any(cell => cell.Cell.ShowsPageCount);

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

            var measurement = _cells[i].Cell.Measure(new Size(Width(widths, i), available.Height), page);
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
                height = Math.Max(height, _cells[i].Cell.Measure(new Size(Width(widths, i), available.Height), page).Size.Height);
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
            var (place, cell) = _cells[i];
            var space = new Size(Width(widths, i), height);
            var fit = cell.Measure(space, page).Fit;
            canvas.PushOffset(TableColumns.Left(widths, place.Column), 0);
            advanced |= cell.Draw(space, canvas, page);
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
        foreach (var (_, cell) in _cells)
        {
            cell.Reset();
        }
    }

    /// <summary>
    /// Raises each cell's column in <paramref name="needs"/> to the width the cell measures at an infinite width and
    /// <paramref name="height"/>, which the table makes larger than any page. A cell that spans columns doesn't count
    /// (TB-02), and nor does one that fits nothing even there, which has no size.
    /// </summary>
    public void AddNeeds(double[] needs, double height, PageContext page)
    {
        ArgumentNullException.ThrowIfNull(needs);
        foreach (var (place, cell) in _cells)
        {
            if (place.ColumnSpan > 1)
            {
                continue;
            }

            var measurement = cell.Measure(new Size(double.PositiveInfinity, height), page);
            if (measurement.Fit != Fit.None)
            {
                needs[place.Column] = Math.Max(needs[place.Column], measurement.Size.Width);
            }
        }
    }

    private double Width(double[] widths, int cell) => TableColumns.Width(widths, _cells[cell].Place.Column, _cells[cell].Place.ColumnSpan);
}
