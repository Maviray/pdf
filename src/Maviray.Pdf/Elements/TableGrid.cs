using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// A grid of a table: its header, its body or its footer (spec TB-03). It places its cells, holds its rows, which its
/// owner adopts, and finds its bands (TB-04). It measures and draws rows that never split: a band of several rows, or a
/// whole header or footer.
/// </summary>
internal sealed class TableGrid
{
    private readonly TableRow[] _rows;
    private readonly TableBand[] _bands;

    /// <param name="columns">The table's columns.</param>
    /// <param name="cells">The grid's cells, in reading order.</param>
    /// <param name="adopt">Makes a row the owner's child, so its path runs through the owner (TB-06).</param>
    /// <exception cref="ArgumentOutOfRangeException">A cell's spans are out of their ranges.</exception>
    public TableGrid(TableColumns columns, IReadOnlyList<TableCell> cells, Func<TableRow, TableRow> adopt)
    {
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(cells);
        ArgumentNullException.ThrowIfNull(adopt);
        var places = TablePlacement.Place(columns.Count, [.. cells.Select(cell => (cell.ColumnSpan, cell.RowSpan))]);
        var rowCount = places.Length == 0 ? 0 : places[^1].Row + 1;
        var ends = new int[rowCount];
        var starting = new List<(TablePlace Place, Element Content)>[rowCount];
        for (var r = 0; r < rowCount; r++)
        {
            ends[r] = r;
            starting[r] = [];
        }

        for (var i = 0; i < places.Length; i++)
        {
            var place = places[i];
            starting[place.Row].Add((place, cells[i].Content));
            ends[place.Row] = Math.Max(ends[place.Row], place.Row + place.RowSpan - 1);
        }

        _rows = [.. starting.Select((row, r) => adopt(new TableRow(r + 1, columns, row)))];
        _bands = [.. FindBands(ends)];
    }

    public IReadOnlyList<TableRow> Rows => _rows;

    public IReadOnlyList<TableBand> Bands => _bands;

    public bool ShowsPageCount => _rows.Any(row => row.ShowsPageCount);

    public void Reset()
    {
        foreach (var row in _rows)
        {
            row.Reset();
        }
    }

    /// <summary>Raises each column's need in <paramref name="needs"/> to its widest cell's, as <see cref="TableRow.AddNeeds"/>.</summary>
    public void AddNeeds(double[] needs, double height, PageContext page)
    {
        foreach (var row in _rows)
        {
            row.AddNeeds(needs, height, page);
        }
    }

    /// <summary>
    /// Measures the rows of <paramref name="band"/>, which never split, and fills their <paramref name="heights"/>, by
    /// row (TB-04). Each cell is measured at the width of its columns and the space's height. A cell that isn't
    /// <see cref="Fit.Full"/> there gives its measurement unchanged, a <see cref="Fit.None"/> first. Otherwise each row is
    /// as tall as its tallest cell that starts and ends in it, and a cell that spans rows grows its last row by what it
    /// needs more than its rows together. Spans grow rows in the order they end, so a later one counts what an earlier
    /// one grew, and the rows grow the least (P2.7 plan, ruling 4).
    /// </summary>
    /// <returns><see cref="Fit.Full"/> with the width of all columns and the rows' total when the total fits, and
    /// otherwise <see cref="Fit.Partial"/> with no size, from the band's first row.</returns>
    public Measurement Measure(TableBand band, double[] widths, Size space, PageContext page, double[] heights)
    {
        ArgumentNullException.ThrowIfNull(widths);
        ArgumentNullException.ThrowIfNull(heights);
        var spanning = new List<(TablePlace Place, double Height)>();
        Measurement? split = null;
        for (var r = band.First; r <= band.Last; r++)
        {
            heights[r] = 0;
            foreach (var (place, cell) in _rows[r].Cells)
            {
                var measurement = cell.Measure(new Size(TableColumns.Width(widths, place.Column, place.ColumnSpan), space.Height), page);
                if (measurement.Fit == Fit.None)
                {
                    return measurement;
                }

                if (measurement.Fit == Fit.Partial)
                {
                    split ??= measurement;
                }
                else if (place.RowSpan == 1)
                {
                    heights[r] = Math.Max(heights[r], measurement.Size.Height);
                }
                else
                {
                    spanning.Add((place, measurement.Size.Height));
                }
            }
        }

        if (split is { } partial)
        {
            return partial;
        }

        // A stable sort, so spans that end in the same row keep their reading order; the result is the same either way.
        foreach (var (place, height) in spanning.OrderBy(span => span.Place.Row + span.Place.RowSpan))
        {
            var last = place.Row + place.RowSpan - 1;
            var rows = Sum(heights, place.Row, last);
            if (height > rows)
            {
                heights[last] += height - rows;
            }
        }

        var total = Sum(heights, band.First, band.Last);
        return LayoutTolerance.Fits(total, space.Height)
            ? Measurement.Full(new Size(widths.Sum(), total), _rows[band.First])
            : Measurement.Partial(default, _rows[band.First], space);
    }

    /// <summary>
    /// Draws the rows of <paramref name="band"/> at their <paramref name="heights"/>, which <see cref="Measure"/> filled:
    /// each cell at its columns' x and width, below the band's rows above it, and at the height of its rows, so
    /// backgrounds and borders line up (TB-04).
    /// </summary>
    /// <returns>Whether any cell advanced.</returns>
    public bool Draw(TableBand band, double[] widths, double[] heights, ICanvas canvas, PageContext page)
    {
        ArgumentNullException.ThrowIfNull(widths);
        ArgumentNullException.ThrowIfNull(heights);
        ArgumentNullException.ThrowIfNull(canvas);
        var advanced = false;
        var y = 0.0;
        for (var r = band.First; r <= band.Last; r++)
        {
            foreach (var (place, cell) in _rows[r].Cells)
            {
                var space = new Size(
                    TableColumns.Width(widths, place.Column, place.ColumnSpan),
                    Sum(heights, place.Row, place.Row + place.RowSpan - 1));
                canvas.PushOffset(TableColumns.Left(widths, place.Column), y);
                advanced |= cell.Draw(space, canvas, page);
                canvas.PopOffset();
            }

            y += heights[r];
        }

        return advanced;
    }

    /// <summary>The bands: a row and the rows its spans reach, merged with every band that shares a row.</summary>
    /// <param name="ends">Each row's last row that a span starting in it reaches.</param>
    private static IEnumerable<TableBand> FindBands(int[] ends)
    {
        var first = 0;
        while (first < ends.Length)
        {
            var last = ends[first];
            for (var r = first + 1; r <= last; r++)
            {
                last = Math.Max(last, ends[r]);
            }

            yield return new TableBand(first, last);
            first = last + 1;
        }
    }

    private static double Sum(double[] heights, int first, int last)
    {
        var sum = 0.0;
        for (var r = first; r <= last; r++)
        {
            sum += heights[r];
        }

        return sum;
    }
}
