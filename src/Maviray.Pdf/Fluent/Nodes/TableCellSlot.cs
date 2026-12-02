namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>A table cell's container, with the columns and rows it spans (spec TB-01).</summary>
internal readonly record struct TableCellSlot(ContainerSlot Slot, int ColumnSpan, int RowSpan);
