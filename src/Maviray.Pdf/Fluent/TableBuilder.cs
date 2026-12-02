using Maviray.Pdf.Fluent.Nodes;

namespace Maviray.Pdf;

/// <summary>
/// Builds a table: its columns first, then its cells in reading order, each in the next place of a row, from left to
/// right. A row is as tall as its tallest cell. A row that doesn't fit below the rows before it moves to the next page
/// whole. The first row on a page splits instead, and continues on the next.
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

    /// <summary>The next cell: the next place in the row, or the first of the next row when the row is full.</summary>
    /// <returns>The cell's container, which takes its content.</returns>
    /// <exception cref="InvalidOperationException">The columns aren't set yet.</exception>
    public IContainer Cell()
    {
        if (_node.Columns is null)
        {
            throw new InvalidOperationException("A table's columns come first: call Columns before Cell.");
        }

        var slot = new ContainerSlot();
        _node.Cells.Add(slot);
        return slot;
    }

    private void ThrowIfSet()
    {
        if (_node.Columns is not null)
        {
            throw new InvalidOperationException("A table's columns are set once.");
        }
    }
}
