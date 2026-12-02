namespace Maviray.Pdf.Elements;

/// <summary>Places a grid's cells (spec TB-03).</summary>
internal static class TablePlacement
{
    /// <summary>
    /// Each cell's place, in order. A cell takes the first place after the cell before it, in reading order, with its
    /// column span of free columns side by side in one row. When the rest of a row has none, it looks in the next row,
    /// from its first column. A place a row span above has taken isn't free. The grid's rows are the last row a cell
    /// starts in and those above it, and each row span is cut there.
    /// </summary>
    /// <param name="columnCount">The grid's columns.</param>
    /// <param name="spans">Each cell's column span and row span, in reading order.</param>
    /// <exception cref="ArgumentOutOfRangeException">A column span isn't from 1 to <paramref name="columnCount"/>, or a row
    /// span is less than 1.</exception>
    public static TablePlace[] Place(int columnCount, IReadOnlyList<(int ColumnSpan, int RowSpan)> spans)
    {
        ArgumentNullException.ThrowIfNull(spans);
        var places = new TablePlace[spans.Count];
        var taken = new HashSet<(int Row, int Column)>();
        var (row, column) = (0, 0);
        for (var i = 0; i < spans.Count; i++)
        {
            var (columnSpan, rowSpan) = spans[i];
            CheckSpans(columnCount, columnSpan, rowSpan, nameof(spans), nameof(spans));
            while (!Free(taken, row, column, columnSpan, columnCount))
            {
                (row, column) = column + 1 + columnSpan > columnCount ? (row + 1, 0) : (row, column + 1);
            }

            for (var r = row; r < row + rowSpan; r++)
            {
                for (var c = column; c < column + columnSpan; c++)
                {
                    _ = taken.Add((r, c));
                }
            }

            places[i] = new TablePlace(row, column, columnSpan, rowSpan);
            column += columnSpan;
        }

        var rows = places.Length == 0 ? 0 : places.Max(place => place.Row) + 1;
        return [.. places.Select(place => place with { RowSpan = Math.Min(place.RowSpan, rows - place.Row) })];
    }

    /// <summary>Checks a cell's spans, which the caller passed as <paramref name="columnParameter"/> and <paramref name="rowParameter"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A span is out of its range.</exception>
    public static void CheckSpans(int columnCount, int columnSpan, int rowSpan, string columnParameter, string rowParameter)
    {
        if (columnSpan < 1 || columnSpan > columnCount)
        {
            var columns = columnCount == 1 ? "1 column" : $"{columnCount} columns";
            throw new ArgumentOutOfRangeException(columnParameter, columnSpan, $"A cell's column span is from 1 to the table's {columns}.");
        }

        if (rowSpan < 1)
        {
            throw new ArgumentOutOfRangeException(rowParameter, rowSpan, "A cell's row span is 1 or more.");
        }
    }

    /// <summary>Whether <paramref name="columnSpan"/> columns from <paramref name="column"/> are in the grid and free.</summary>
    private static bool Free(HashSet<(int Row, int Column)> taken, int row, int column, int columnSpan, int columnCount)
    {
        if (column + columnSpan > columnCount)
        {
            return false;
        }

        for (var c = column; c < column + columnSpan; c++)
        {
            if (taken.Contains((row, c)))
            {
                return false;
            }
        }

        return true;
    }
}
