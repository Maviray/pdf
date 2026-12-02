namespace Maviray.Pdf.Elements;

/// <summary>
/// A table's columns, and their widths (spec TB-02). They are resolved as a Row's items are (L-06), without spacing:
/// fixed columns get their widths, and flexible ones share what is left by weight.
/// </summary>
internal sealed class TableColumns
{
    private readonly TableColumn[] _columns;
    private readonly double _weights;

    /// <param name="columns">The columns, from left to right: at least one, each fixed or flexible.</param>
    /// <exception cref="ArgumentException">There are no columns.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A column is <see cref="RowItemKind.Auto"/>, a fixed width is negative
    /// or not finite, or a weight isn't positive and finite.</exception>
    public TableColumns(IEnumerable<TableColumn> columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        _columns = [.. columns];
        if (_columns.Length == 0)
        {
            throw new ArgumentException("A table has at least one column.", nameof(columns));
        }

        foreach (var (kind, value) in _columns)
        {
            switch (kind)
            {
                case RowItemKind.Fixed when !(double.IsFinite(value) && value >= 0):
                    throw new ArgumentOutOfRangeException(nameof(columns), value, "A fixed column's width must be zero or more, and finite.");
                case RowItemKind.Flex when !(double.IsFinite(value) && value > 0):
                    throw new ArgumentOutOfRangeException(nameof(columns), value, "A flex column's weight must be positive and finite.");
                case RowItemKind.Fixed:
                    FixedWidth += value;
                    break;
                case RowItemKind.Flex:
                    _weights += value;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(columns), kind, "A table column is fixed or flex.");
            }
        }
    }

    public int Count => _columns.Length;

    /// <summary>The sum of the fixed columns' widths.</summary>
    public double FixedWidth { get; }

    /// <summary>
    /// Each column's width in a table <paramref name="width"/> wide: fixed columns get theirs, and flexible ones share
    /// what is left after them by weight, or nothing when nothing is left.
    /// </summary>
    public double[] Widths(double width)
    {
        var left = Math.Max(0, width - FixedWidth);
        var widths = new double[_columns.Length];
        for (var i = 0; i < _columns.Length; i++)
        {
            var (kind, value) = _columns[i];
            widths[i] = kind == RowItemKind.Fixed ? value : left * value / _weights;
        }

        return widths;
    }

    /// <summary>The x of <paramref name="column"/>: the widths of the columns left of it.</summary>
    public static double Left(double[] widths, int column)
    {
        ArgumentNullException.ThrowIfNull(widths);
        var x = 0.0;
        for (var i = 0; i < column; i++)
        {
            x += widths[i];
        }

        return x;
    }

    /// <summary>The width of <paramref name="span"/> columns from <paramref name="column"/>: a cell's width (TB-02).</summary>
    public static double Width(double[] widths, int column, int span)
    {
        ArgumentNullException.ThrowIfNull(widths);
        var width = 0.0;
        for (var i = column; i < column + span; i++)
        {
            width += widths[i];
        }

        return width;
    }

    /// <summary>
    /// The narrowest width at which each flexible column, sharing by weight, is at least as wide as its need, as a Row's
    /// flexible items at an infinite width (L-06). The needs of fixed columns don't count.
    /// </summary>
    /// <param name="needs">Each column's need, by its index.</param>
    public double NeededWidth(IReadOnlyList<double> needs)
    {
        ArgumentNullException.ThrowIfNull(needs);
        var widthPerWeight = 0.0;
        for (var i = 0; i < _columns.Length; i++)
        {
            if (_columns[i].Kind == RowItemKind.Flex)
            {
                widthPerWeight = Math.Max(widthPerWeight, needs[i] / _columns[i].Value);
            }
        }

        return FixedWidth + (widthPerWeight * _weights);
    }
}
