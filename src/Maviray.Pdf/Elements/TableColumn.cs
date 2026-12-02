namespace Maviray.Pdf.Elements;

/// <summary>A column of a table (spec TB-02).</summary>
/// <param name="Kind">How the column gets its width: <see cref="RowItemKind.Fixed"/> or <see cref="RowItemKind.Flex"/>.</param>
/// <param name="Value">The width in points for a fixed column, and the weight for a flexible one.</param>
internal readonly record struct TableColumn(RowItemKind Kind, double Value);
