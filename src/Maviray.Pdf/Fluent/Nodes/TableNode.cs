using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>
/// A <c>Table</c> call: its columns, which the callback must set, its body cells in reading order, and its header and
/// footer cells, which a <c>Header</c> or <c>Footer</c> call sets before it runs its callback.
/// </summary>
internal sealed class TableNode : Node
{
    public IReadOnlyList<TableColumn>? Columns { get; set; }

    public List<TableCellSlot> Cells { get; } = [];

    public List<TableCellSlot>? Header { get; set; }

    public List<TableCellSlot>? Footer { get; set; }

    public override Element Build(BuildContext context) =>
        new Table(
            Columns ?? throw new InvalidOperationException("A table needs its columns."),
            Build(Header, context),
            Build(Cells, context),
            Build(Footer, context));

    private static TableCell[] Build(List<TableCellSlot>? cells, BuildContext context) =>
        cells is null ? [] : [.. cells.Select(cell => new TableCell(cell.Slot.Build(context), cell.ColumnSpan, cell.RowSpan))];
}
