using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>A cell of a table's grid, in reading order, with the columns and rows it spans (spec TB-01, TB-03).</summary>
/// <param name="Content">What the cell holds.</param>
/// <param name="ColumnSpan">The columns it takes side by side: from 1 to the table's columns.</param>
/// <param name="RowSpan">The rows it takes: 1 or more, cut at its grid's last row.</param>
internal readonly record struct TableCell(Element Content, int ColumnSpan = 1, int RowSpan = 1);
