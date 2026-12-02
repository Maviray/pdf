using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Tests.Elements;

/// <summary>Tables of body cells only, for the tests that need no header or footer.</summary>
internal static class Tables
{
    /// <summary>A table whose cells each take one place.</summary>
    public static Table Of(IEnumerable<TableColumn> columns, IEnumerable<Element> cells) =>
        Of(columns, cells.Select(cell => new TableCell(cell)));

    public static Table Of(IEnumerable<TableColumn> columns, IEnumerable<TableCell> cells) => new(columns, [], cells, []);
}
