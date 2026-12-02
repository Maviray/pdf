using Maviray.Pdf.Elements;

namespace Maviray.Pdf.Tests.Elements;

// A table's columns (spec TB-02): resolved as a Row's items are (L-06), without spacing.
public sealed class TableColumnsTests
{
    [Fact]
    public void WidthsInEachOrder()
    {
        Assert.Equal([40.0, 375, 80], new TableColumns([Fixed(40), Flex(1), Fixed(80)]).Widths(495));
        Assert.Equal([100.0, 95, 300], new TableColumns([Flex(1), Fixed(95), Flex(3)]).Widths(495));
        Assert.Equal([300.0, 0, 195], new TableColumns([Fixed(300), Flex(1), Fixed(195)]).Widths(495));
    }

    [Fact]
    public void ItKnowsItsCountAndFixedWidth()
    {
        var columns = new TableColumns([Fixed(40), Flex(1), Fixed(80)]);

        Assert.Equal((3, 120.0), (columns.Count, columns.FixedWidth));
    }

    // Flex 1 needs 100 per weight and Flex 2 needs 150, so both get 150 per weight. The fixed column's need doesn't count.
    [Fact]
    public void NeededWidthCoversEachFlexColumn()
    {
        var columns = new TableColumns([Fixed(50), Flex(1), Flex(2)]);

        Assert.Equal(500, columns.NeededWidth([999, 100, 300]));
        Assert.Equal(150, new TableColumns([Fixed(100), Fixed(50)]).NeededWidth([999, 999]));
    }

    [Fact]
    public void ItRefusesNoColumns() => Assert.Throws<ArgumentException>(() => new TableColumns([]));

    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void ItRefusesABadFixedWidth(double width) =>
        Assert.Equal("columns", Assert.Throws<ArgumentOutOfRangeException>(() => new TableColumns([Fixed(width)])).ParamName);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void ItRefusesABadWeight(double weight) =>
        Assert.Equal("columns", Assert.Throws<ArgumentOutOfRangeException>(() => new TableColumns([Flex(weight)])).ParamName);

    [Fact]
    public void ItRefusesAnAutoColumn() =>
        Assert.Equal("columns", Assert.Throws<ArgumentOutOfRangeException>(() => new TableColumns([new TableColumn(RowItemKind.Auto, 0)])).ParamName);

    private static TableColumn Fixed(double width) => new(RowItemKind.Fixed, width);

    private static TableColumn Flex(double weight) => new(RowItemKind.Flex, weight);
}
