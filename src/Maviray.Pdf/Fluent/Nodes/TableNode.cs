using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>A <c>Table</c> call: its columns, which the callback must set, and its cells in reading order.</summary>
internal sealed class TableNode : Node
{
    public IReadOnlyList<TableColumn>? Columns { get; set; }

    public List<ContainerSlot> Cells { get; } = [];

    public override Element Build(BuildContext context) =>
        new Table(
            Columns ?? throw new InvalidOperationException("A table needs its columns."),
            [],
            [.. Cells.Select(cell => new TableCell(cell.Build(context)))],
            []);
}
