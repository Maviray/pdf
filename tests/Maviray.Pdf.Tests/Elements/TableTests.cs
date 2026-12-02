using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Elements;

// A table on one page (spec TB-02, TB-04, TB-06). A SpaceProbe draws the whole space it is given, so its rectangle shows a
// cell's x, y, width and height.
public sealed class TableTests
{
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly Size Space = new(495, 742);

    [Fact]
    public void ColumnsInEachOrder()
    {
        var table = new Table([Fixed(40), Flex(1), Fixed(80)], [Probe(10, 20), Probe(10, 20), Probe(10, 20)]);

        var (measurement, calls) = ElementCanvas.Draw(table, Space);

        Assert.Equal((Fit.Full, new Size(495, 20)), (measurement.Fit, measurement.Size));
        Assert.Equal([(0.0, 40.0), (40, 375), (415, 80)], calls.Select(call => (call.X, call.Width)));
    }

    [Fact]
    public void OnlyFixedColumnsMakeANarrowerTable()
    {
        var table = new Table([Fixed(100), Fixed(50)], [Probe(10, 20), Probe(10, 20)]);

        Assert.Equal(new Size(150, 20), table.Measure(Space, Page()).Size);
    }

    [Fact]
    public void FixedColumnsWiderThanTheSpaceThrow()
    {
        var withCell = new Table([Fixed(300), Fixed(320)], [Probe(10, 10)]);
        var without = new Table([Fixed(300), Fixed(320)], []);

        var error = Assert.Throws<LayoutException>(() => withCell.Measure(Space, Page()));
        var empty = Assert.Throws<LayoutException>(() => without.Measure(Space, Page()));

        Assert.Equal("Page 1 > Table", error.ElementPath);
        Assert.Equal("Page 1 > Table: its fixed columns need 620 pt, and the space is 495 pt.", error.Message);
        Assert.Equal(error.Message, empty.Message);
        Assert.Equal(Fit.Full, new Table([Fixed(495)], [Probe(10, 10)]).Measure(Space, Page()).Fit);
    }

    [Fact]
    public void CellsTakeTheirPlacesInReadingOrder()
    {
        var table = new Table([Flex(1), Flex(1), Flex(1)], Enumerable.Range(0, 7).Select(_ => (Element)Probe(10, 10)));

        var calls = ElementCanvas.Draw(table, Space).Calls;

        Assert.Equal([0.0, 0, 0, 10, 10, 10, 20], calls.Select(call => call.Y));
        Assert.Equal([0.0, 165, 330, 0, 165, 330, 0], calls.Select(call => call.X));
    }

    [Fact]
    public void ACellIsNamedByItsRowAndColumn()
    {
        var table = new Table([Flex(1), Flex(1), Flex(1)], [Probe(10, 10), new FixedBlock("Big", 10, 800, Blue), Probe(10, 10)]);

        var measurement = table.Measure(Space, Page());

        Assert.Equal((Fit.None, "Table > Row 1 > Cell 2 > Big"), (measurement.Fit, measurement.Source.Path));
    }

    [Fact]
    public void ARowIsAsTallAsItsTallestCellAndEachCellIsDrawnAtIt()
    {
        var table = new Table([Fixed(50), Fixed(50), Fixed(50)], [Probe(10, 10), Probe(10, 30), Probe(10, 0), Probe(10, 10)]);

        var (measurement, calls) = ElementCanvas.Draw(table, Space);

        Assert.Equal(40, measurement.Size.Height);
        Assert.Equal([30.0, 30, 30], calls.Take(3).Select(call => call.Height));
        Assert.Equal(30, calls[3].Y);
    }

    [Fact]
    public void EmptyCellsAndPlacesDrawNothing()
    {
        var table = new Table([Fixed(50), Fixed(50)], [Probe(10, 10), new Column([], 0), Probe(10, 10)]);
        var empty = new Table([Fixed(50), Fixed(50)], [new Column([], 0), new Column([], 0), new Column([], 0)]);

        var calls = ElementCanvas.Draw(table, Space).Calls;
        var measurement = empty.Measure(Space, Page());

        Assert.Equal([(0.0, 0.0), (0, 10)], calls.Select(call => (call.X, call.Y)));
        Assert.Equal((Fit.Full, 0.0), (measurement.Fit, measurement.Size.Height));
        Assert.True(empty.Draw(Space, NullCanvas.Instance, Page()));
    }

    [Fact]
    public void ATableWithoutCellsIsFullWithNoSize()
    {
        var table = new Table([Fixed(50), Flex(1)], []);

        var measurement = table.Measure(Space, Page());

        Assert.Equal((Fit.Full, default(Size)), (measurement.Fit, measurement.Size));
        Assert.True(table.Draw(Space, NullCanvas.Instance, Page()));
    }

    // Flex 1 needs 100 per weight and Flex 2 needs 150, so both get 150 per weight: 50 + 150 + 300.
    [Fact]
    public void AtAnInfiniteWidthFlexColumnsCoverTheirWidestCell()
    {
        var table = new Table(
            [Fixed(50), Flex(1), Flex(2)],
            [Probe(10, 10), Probe(100, 10), Probe(60, 10), Probe(10, 10), Probe(30, 10), Probe(300, 10)]);

        var measurement = table.Measure(new Size(double.PositiveInfinity, 742), Page());
        var calls = ElementCanvas.Draw(table, new Size(measurement.Size.Width, 742)).Calls;

        Assert.Equal((Fit.Full, new Size(500, 20)), (measurement.Fit, measurement.Size));
        Assert.Equal([(0.0, 50.0), (50, 150), (200, 300)], calls.Take(3).Select(call => (call.X, call.Width)));
    }

    private static SpaceProbe Probe(double width, double height) => new("Probe", width, height, Blue);

    private static TableColumn Fixed(double width) => new(RowItemKind.Fixed, width);

    private static TableColumn Flex(double weight) => new(RowItemKind.Flex, weight);

    private static PageContext Page() => new(1, 1, isRenderPass: true);
}
