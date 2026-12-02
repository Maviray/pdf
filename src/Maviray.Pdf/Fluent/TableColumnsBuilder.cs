using Maviray.Pdf.Elements;
using Maviray.Pdf.Fluent.Nodes;

namespace Maviray.Pdf;

/// <summary>
/// The columns of a table, from left to right. Fixed columns get their width, and flexible ones share what is left by
/// weight.
/// </summary>
public sealed class TableColumnsBuilder
{
    private readonly List<TableColumn> _columns = [];
    private bool _closed;

    internal TableColumnsBuilder()
    {
    }

    /// <summary>A column of a fixed width.</summary>
    /// <param name="width">The width in points, zero or more and finite.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="width"/> is negative or not finite.</exception>
    /// <exception cref="InvalidOperationException">The <c>Columns</c> callback has returned.</exception>
    public TableColumnsBuilder Fixed(double width) => Fixed(width, Unit.Point);

    /// <summary>A column of a fixed width.</summary>
    /// <param name="width">The width, zero or more and finite.</param>
    /// <param name="unit">The width's unit.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="width"/> is negative or not finite, or <paramref name="unit"/> isn't defined.</exception>
    /// <exception cref="InvalidOperationException">The <c>Columns</c> callback has returned.</exception>
    public TableColumnsBuilder Fixed(double width, Unit unit) => Add(RowItemKind.Fixed, Units.ToPoints(width, unit, nameof(width)));

    /// <summary>A column that shares the width left after the fixed columns, by weight.</summary>
    /// <param name="weight">Its share, positive and finite.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="weight"/> isn't positive and finite.</exception>
    /// <exception cref="InvalidOperationException">The <c>Columns</c> callback has returned.</exception>
    public TableColumnsBuilder Flex(double weight = 1)
    {
        if (!(double.IsFinite(weight) && weight > 0))
        {
            throw new ArgumentOutOfRangeException(nameof(weight), weight, "A weight must be positive and finite.");
        }

        return Add(RowItemKind.Flex, weight);
    }

    /// <summary>Ends the builder, so the table's columns can't change once its cells are placed, and returns them.</summary>
    internal TableColumn[] Close()
    {
        _closed = true;
        return [.. _columns];
    }

    private TableColumnsBuilder Add(RowItemKind kind, double value)
    {
        if (_closed)
        {
            throw new InvalidOperationException("The table's columns are set: add them in the Columns callback.");
        }

        _columns.Add(new TableColumn(kind, value));
        return this;
    }
}
