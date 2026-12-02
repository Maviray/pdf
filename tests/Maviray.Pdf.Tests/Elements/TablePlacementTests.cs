using Maviray.Pdf.Elements;

namespace Maviray.Pdf.Tests.Elements;

// Placing a grid's cells (spec TB-03). Spans are written (column span, row span), and places (row, column, column span,
// row span), rows and columns from 0.
public sealed class TablePlacementTests
{
    [Fact]
    public void CellsTakeTheirPlacesInReadingOrder()
    {
        var places = TablePlacement.Place(3, [.. Enumerable.Repeat((1, 1), 7)]);

        Assert.Equal([At(0, 0), At(0, 1), At(0, 2), At(1, 0), At(1, 1), At(1, 2), At(2, 0)], places);
    }

    [Fact]
    public void AColumnSpanTakesFreeColumnsSideBySide()
    {
        var places = TablePlacement.Place(3, [(2, 1), (1, 1), (1, 1)]);

        Assert.Equal([At(0, 0, 2), At(0, 2), At(1, 0)], places);
    }

    [Fact]
    public void ACellThatDoesntFitTheRestOfItsRowStartsTheNext()
    {
        var places = TablePlacement.Place(3, [(1, 1), (1, 1), (2, 1), (1, 1)]);

        Assert.Equal([At(0, 0), At(0, 1), At(1, 0, 2), At(1, 2)], places);
    }

    [Fact]
    public void APlaceARowSpanTookIsntFree()
    {
        var places = TablePlacement.Place(2, [(1, 2), (1, 1), (1, 1), (1, 1)]);

        Assert.Equal([At(0, 0, 1, 2), At(0, 1), At(1, 1), At(2, 0)], places);
    }

    [Fact]
    public void AColumnSpanLooksPastPlacesARowSpanTook()
    {
        var places = TablePlacement.Place(3, [(1, 1), (1, 2), (1, 1), (2, 1)]);

        Assert.Equal([At(0, 0), At(0, 1, 1, 2), At(0, 2), At(2, 0, 2)], places);
    }

    [Fact]
    public void ARowSpanEndsAtTheLastRowACellStartsIn()
    {
        Assert.Equal([At(0, 0), At(0, 1)], TablePlacement.Place(2, [(1, 3), (1, 1)]));
        Assert.Equal([At(0, 0, 1, 2), At(0, 1), At(1, 1)], TablePlacement.Place(2, [(1, 3), (1, 1), (1, 1)]));
    }

    // A row span as long as it can be reads as "to the end of the table". From row 1, row + span overflows an int.
    [Fact]
    public void ARowSpanAsLongAsItCanBeEndsAtTheLastRow()
    {
        var places = TablePlacement.Place(2, [(1, 1), (1, 1), (1, int.MaxValue), (1, 1), (1, 1), (1, 1)]);

        Assert.Equal([At(0, 0), At(0, 1), At(1, 0, 1, 3), At(1, 1), At(2, 1), At(3, 1)], places);
    }

    // Marking each place a span takes would take 2^31 steps for each column.
    [Fact]
    public void ARowSpanAsLongAsItCanBeAcrossEveryColumnTakesNoTime()
    {
        Assert.Equal([At(0, 0, 4)], TablePlacement.Place(4, [(4, int.MaxValue)]));
        Assert.Equal([At(0, 0), At(1, 0, 4)], TablePlacement.Place(4, [(1, 1), (4, int.MaxValue)]));
    }

    [Fact]
    public void ACellWithNoPlaceLeftThrows()
    {
        var everyColumn = Assert.Throws<InvalidOperationException>(() => TablePlacement.Place(4, [(4, int.MaxValue), (1, 1)]));
        var tooWide = Assert.Throws<InvalidOperationException>(() => TablePlacement.Place(2, [(1, int.MaxValue), (1, 1), (2, 1)]));

        Assert.Equal("A table cell has no free place: row spans that reach the end of the table take the columns it needs.", everyColumn.Message);
        Assert.Equal(everyColumn.Message, tooWide.Message);
    }

    [Fact]
    public void BadSpansThrow()
    {
        var zero = Assert.Throws<ArgumentOutOfRangeException>(() => TablePlacement.Place(3, [(1, 1), (0, 1)]));
        var wide = Assert.Throws<ArgumentOutOfRangeException>(() => TablePlacement.Place(3, [(4, 1)]));
        var rows = Assert.Throws<ArgumentOutOfRangeException>(() => TablePlacement.Place(3, [(1, 0)]));

        Assert.StartsWith("A cell's column span is from 1 to the table's 3 columns.", zero.Message, StringComparison.Ordinal);
        Assert.StartsWith("A cell's column span is from 1 to the table's 3 columns.", wide.Message, StringComparison.Ordinal);
        Assert.StartsWith("A cell's row span is 1 or more.", rows.Message, StringComparison.Ordinal);
        Assert.All([zero, wide, rows], error => Assert.Equal("spans", error.ParamName));
        Assert.Empty(TablePlacement.Place(3, []));
    }

    private static TablePlace At(int row, int column, int columnSpan = 1, int rowSpan = 1) => new(row, column, columnSpan, rowSpan);
}
