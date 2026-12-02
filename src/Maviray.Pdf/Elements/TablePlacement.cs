namespace Maviray.Pdf.Elements;

/// <summary>Places a grid's cells (spec TB-03).</summary>
internal static class TablePlacement
{
    /// <summary>
    /// Each cell's place, in order. A cell takes the first place after the cell before it, in reading order, with its
    /// column span of free columns side by side in one row. When the rest of a row has none, it looks in the next row,
    /// from its first column. A place a row span above has taken isn't free. The grid's rows are the last row a cell
    /// starts in and those above it, and each row span is cut there, so a span as long as an int can be reads as "to
    /// the end of the table".
    /// </summary>
    /// <param name="columnCount">The grid's columns.</param>
    /// <param name="spans">Each cell's column span and row span, in reading order.</param>
    /// <exception cref="ArgumentOutOfRangeException">A column span isn't from 1 to <paramref name="columnCount"/>, or a row
    /// span is less than 1.</exception>
    /// <exception cref="InvalidOperationException">A cell has no free place, because row spans to the end of the table take
    /// the columns it needs.</exception>
    public static TablePlace[] Place(int columnCount, IReadOnlyList<(int ColumnSpan, int RowSpan)> spans)
    {
        ArgumentNullException.ThrowIfNull(spans);
        var places = new TablePlace[spans.Count];

        // The row from which each column is free again. Cells come in reading order, so a place in a column is taken
        // exactly when its row is above that one, and the cost is per column rather than per place (P2.7 review).
        var freeFrom = new int[Math.Max(0, columnCount)];
        var (row, column) = (0, 0);
        for (var i = 0; i < spans.Count; i++)
        {
            var (columnSpan, rowSpan) = spans[i];
            CheckSpans(columnCount, columnSpan, rowSpan, nameof(spans), nameof(spans));
            (row, column) = FirstFree(freeFrom, row, column, columnSpan);

            // A span past the last int stops there, and then takes its columns to the end.
            var end = rowSpan > int.MaxValue - row ? int.MaxValue : row + rowSpan;
            Array.Fill(freeFrom, end, column, columnSpan);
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

    /// <summary>
    /// The first place from (<paramref name="row"/>, <paramref name="column"/>), in reading order, with
    /// <paramref name="columnSpan"/> free columns side by side. Rows where no such place is free are passed over at once.
    /// </summary>
    /// <exception cref="InvalidOperationException">Row spans to the end of the table take the columns for good.</exception>
    private static (int Row, int Column) FirstFree(int[] freeFrom, int row, int column, int columnSpan)
    {
        while (true)
        {
            for (var c = column; c + columnSpan <= freeFrom.Length; c++)
            {
                if (FreeFrom(freeFrom, c, columnSpan) <= row)
                {
                    return (row, c);
                }
            }

            // The rest of the row has no place: the next row where one is, from the first column.
            var next = int.MaxValue;
            for (var c = 0; c + columnSpan <= freeFrom.Length; c++)
            {
                next = Math.Min(next, Math.Max(row + 1, FreeFrom(freeFrom, c, columnSpan)));
            }

            if (next == int.MaxValue)
            {
                throw new InvalidOperationException(
                    "A table cell has no free place: row spans that reach the end of the table take the columns it needs.");
            }

            (row, column) = (next, 0);
        }
    }

    /// <summary>The row from which <paramref name="columnSpan"/> columns from <paramref name="column"/> are all free.</summary>
    private static int FreeFrom(int[] freeFrom, int column, int columnSpan)
    {
        var free = 0;
        for (var c = column; c < column + columnSpan; c++)
        {
            free = Math.Max(free, freeFrom[c]);
        }

        return free;
    }
}
