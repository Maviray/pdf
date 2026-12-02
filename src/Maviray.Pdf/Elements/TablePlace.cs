namespace Maviray.Pdf.Elements;

/// <summary>Where a cell is in its grid (spec TB-03): rows and columns from 0, with its row span cut at the grid's last row.</summary>
internal readonly record struct TablePlace(int Row, int Column, int ColumnSpan, int RowSpan);
