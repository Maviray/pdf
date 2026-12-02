using Maviray.Pdf.Elements;
using Maviray.Pdf.Fluent.Nodes;

namespace Maviray.Pdf;

/// <summary>A table's header or footer rows: cells in reading order, placed as the table's own.</summary>
public sealed class TableSectionBuilder
{
    private readonly List<TableCellSlot> _cells;
    private readonly int _columnCount;

    internal TableSectionBuilder(List<TableCellSlot> cells, int columnCount)
    {
        _cells = cells;
        _columnCount = columnCount;
    }

    /// <summary>
    /// The next cell: the first place after the cell before it with <paramref name="columnSpan"/> free columns side by
    /// side, in its row or a later one. A place a row span above has taken isn't free. A row span ends at the last row a
    /// cell starts in, so <see cref="int.MaxValue"/> reaches the end of the table. A cell that such spans leave no place
    /// for makes the document throw <see cref="InvalidOperationException"/> when it is generated.
    /// </summary>
    /// <param name="columnSpan">The columns the cell takes side by side: from 1 to the table's columns.</param>
    /// <param name="rowSpan">The rows the cell takes: 1 or more.</param>
    /// <returns>The cell's container, which takes its content.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="columnSpan"/> or <paramref name="rowSpan"/> is out
    /// of its range.</exception>
    public IContainer Cell(int columnSpan = 1, int rowSpan = 1) => Add(_cells, _columnCount, columnSpan, rowSpan);

    /// <summary>Checks a cell's spans, for both builders, and adds the cell to <paramref name="cells"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A span is out of its range.</exception>
    internal static IContainer Add(List<TableCellSlot> cells, int columnCount, int columnSpan, int rowSpan)
    {
        TablePlacement.CheckSpans(columnCount, columnSpan, rowSpan, nameof(columnSpan), nameof(rowSpan));
        var slot = new ContainerSlot();
        cells.Add(new TableCellSlot(slot, columnSpan, rowSpan));
        return slot;
    }
}
