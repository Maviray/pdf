using Maviray.Pdf.Fluent.Nodes;

namespace Maviray.Pdf;

/// <summary>
/// Builds a table: columns first, then the header rows, the footer rows and the cells, each in reading order. On every
/// page the table is on, the header rows head its rows and the footer rows follow them directly. A row that doesn't fit
/// below the rows before it moves to the next page whole, with the rows a row span holds it to. The first row on a page
/// splits instead, unless a row span holds it to others: rows held together that are taller than a page fail.
/// </summary>
public sealed class TableBuilder
{
    private readonly TableNode _node;

    internal TableBuilder(TableNode node) => _node = node;

    /// <summary>The table's columns, from left to right. It comes first, before any cell, and once.</summary>
    /// <param name="compose">Adds the columns: at least one.</param>
    /// <exception cref="ArgumentNullException"><paramref name="compose"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="compose"/> adds no column.</exception>
    /// <exception cref="InvalidOperationException">The columns are already set.</exception>
    public void Columns(Action<TableColumnsBuilder> compose)
    {
        ArgumentNullException.ThrowIfNull(compose);
        ThrowIfSet();
        var builder = new TableColumnsBuilder();
        compose(builder);
        var columns = builder.Close();

        // The callback may itself have called Columns.
        ThrowIfSet();
        if (columns.Length == 0)
        {
            throw new ArgumentException("A table needs at least one column.", nameof(compose));
        }

        _node.Columns = columns;
    }

    /// <summary>The header rows, drawn whole above the table's rows on every page it is on. After <c>Columns</c>, and once.</summary>
    /// <param name="compose">Adds the header's cells, in reading order.</param>
    /// <exception cref="ArgumentNullException"><paramref name="compose"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The columns aren't set yet, or the header is already set.</exception>
    public void Header(Action<TableSectionBuilder> compose)
    {
        ArgumentNullException.ThrowIfNull(compose);
        var columnCount = ColumnCount(nameof(Header));
        if (_node.Header is not null)
        {
            throw new InvalidOperationException("A table's header is set once.");
        }

        // Set before the callback runs, so a Header call inside it throws.
        _node.Header = [];
        compose(new TableSectionBuilder(_node.Header, columnCount));
    }

    /// <summary>
    /// The footer rows, drawn whole directly below the table's rows on every page it is on. After <c>Columns</c>, and
    /// once.
    /// </summary>
    /// <param name="compose">Adds the footer's cells, in reading order.</param>
    /// <exception cref="ArgumentNullException"><paramref name="compose"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The columns aren't set yet, or the footer is already set.</exception>
    public void Footer(Action<TableSectionBuilder> compose)
    {
        ArgumentNullException.ThrowIfNull(compose);
        var columnCount = ColumnCount(nameof(Footer));
        if (_node.Footer is not null)
        {
            throw new InvalidOperationException("A table's footer is set once.");
        }

        // Set before the callback runs, so a Footer call inside it throws.
        _node.Footer = [];
        compose(new TableSectionBuilder(_node.Footer, columnCount));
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
    /// <exception cref="InvalidOperationException">The columns aren't set yet.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="columnSpan"/> or <paramref name="rowSpan"/> is out
    /// of its range.</exception>
    public IContainer Cell(int columnSpan = 1, int rowSpan = 1) =>
        TableSectionBuilder.Add(_node.Cells, ColumnCount(nameof(Cell)), columnSpan, rowSpan);

    /// <summary>The number of columns, which <paramref name="call"/> needs set first.</summary>
    /// <exception cref="InvalidOperationException">The columns aren't set yet.</exception>
    private int ColumnCount(string call) => _node.Columns?.Count
        ?? throw new InvalidOperationException($"A table's columns come first: call Columns before {call}.");

    private void ThrowIfSet()
    {
        if (_node.Columns is not null)
        {
            throw new InvalidOperationException("A table's columns are set once.");
        }
    }
}
