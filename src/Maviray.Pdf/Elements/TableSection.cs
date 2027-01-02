using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// A table's header or footer rows (spec TB-03, TB-05), named <c>Header</c> or <c>Footer</c> so their paths read as
/// TB-06 shows. Its rows are one grid of the table's columns, and never split: it is <see cref="Fit.Full"/> when all of
/// them fit, and otherwise gives its grid's measurement. It is measured and drawn at the width of the whole table, and
/// draws every row. The table resets it after each draw, so it draws whole again on the next page.
/// </summary>
internal sealed class TableSection : Element
{
    private readonly TableColumns _columns;
    private readonly TableGrid _grid;

    /// <param name="name"><c>Header</c> or <c>Footer</c>.</param>
    /// <param name="columns">The table's columns.</param>
    /// <param name="cells">The section's cells, in reading order.</param>
    public TableSection(string name, TableColumns columns, IReadOnlyList<TableCell> cells)
        : base(name)
    {
        ArgumentNullException.ThrowIfNull(columns);
        _columns = columns;
        _grid = new TableGrid(columns, cells, Adopt<TableRow>);
    }

    public override bool ShowsPageCount => _grid.ShowsPageCount;

    public override Measurement Measure(Size available, PageContext page) =>
        MeasureIn(Space(available, page), page, new double[_grid.Rows.Count]);

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        var heights = new double[_grid.Rows.Count];
        _ = MeasureIn(Space(available, page), page, heights);
        _ = _grid.Draw(All, _columns.Widths(available.Width), heights, canvas, page);
        return true;
    }

    public override void Reset() => _grid.Reset();

    /// <summary>Raises each column's need in <paramref name="needs"/> to its widest cell's, as <see cref="TableGrid.AddNeeds"/>.</summary>
    public void AddNeeds(double[] needs, double height, PageContext page) => _grid.AddNeeds(needs, height, page);

    private TableBand All => new(0, _grid.Rows.Count - 1);

    private Size Space(Size available, PageContext page) =>
        OwnHeights.Space(this, available, page, static (section, space, on) => section.MeasureIn(space, on, new double[section._grid.Rows.Count]));

    private Measurement MeasureIn(Size available, PageContext page, double[] heights)
    {
        var measurement = _grid.Measure(All, _columns.Widths(available.Width), available, page, heights);
        return measurement.Fit == Fit.Full ? Measurement.Full(measurement.Size, this) : measurement;
    }
}
