using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Elements;

// Cells that span columns and rows (spec TB-02 to TB-05). A SpaceProbe draws the whole space it is given, so its rectangle
// shows a cell's x, y, width and height.
public sealed class TableSpanTests
{
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly Size Space = new(495, 742);

    [Fact]
    public void AColumnSpanIsAsWideAsItsColumns()
    {
        var table = Tables.Of([Fixed(40), Flex(1), Fixed(80)], [Cell(Probe(10, 10), 2), Cell(Probe(10, 10)), Cell(Probe(10, 10))]);

        var calls = ElementCanvas.Draw(table, Space).Calls;

        Assert.Equal([(0.0, 415.0), (415, 80), (0, 40)], calls.Select(call => (call.X, call.Width)));
    }

    [Fact]
    public void ACellThatSpansRowsGrowsTheLastOne()
    {
        var table = Tables.Of([Fixed(100), Fixed(100)], [Cell(Probe(10, 50), 1, 2), Cell(Probe(10, 10)), Cell(Probe(10, 15))]);
        var shorter = Tables.Of([Fixed(100), Fixed(100)], [Cell(Probe(10, 5), 1, 2), Cell(Probe(10, 10)), Cell(Probe(10, 15))]);

        var (measurement, calls) = ElementCanvas.Draw(table, Space);
        var (shorterMeasurement, shorterCalls) = ElementCanvas.Draw(shorter, Space);

        Assert.Equal((Fit.Full, new Size(200, 50)), (measurement.Fit, measurement.Size));
        Assert.Equal([(0.0, 0.0, 100.0, 50.0), (100, 0, 100, 10), (100, 10, 100, 40)], Rectangles(calls));
        Assert.Equal(new Size(200, 25), shorterMeasurement.Size);
        Assert.Equal([25.0, 10, 15], shorterCalls.Select(call => call.Height));
    }

    // A ends at row 4 and B at row 3, so B grows row 3 to 60 first, and A then grows row 4 by the 20 it still needs.
    [Fact]
    public void CellsThatSpanRowsGrowRowsInTheOrderTheyEnd()
    {
        var table = Tables.Of(
            [Fixed(100), Fixed(100)],
            [Cell(Probe(10, 100), 1, 4), Cell(Probe(10, 10)), Cell(Probe(10, 60), 1, 2), Cell(Probe(10, 10))]);

        var (measurement, calls) = ElementCanvas.Draw(table, Space);

        Assert.Equal((Fit.Full, new Size(200, 100)), (measurement.Fit, measurement.Size));
        Assert.Equal([(0.0, 0.0, 100.0, 100.0), (100, 0, 100, 10), (100, 10, 100, 60), (100, 70, 100, 30)], Rectangles(calls));
    }

    [Fact]
    public void AtAnInfiniteWidthACellThatSpansColumnsDoesntCount()
    {
        var table = Tables.Of([Flex(1), Flex(1)], [Cell(Probe(80, 10), 2), Cell(Probe(50, 10)), Cell(Probe(20, 10))]);

        var measurement = table.Measure(new Size(double.PositiveInfinity, 742), Page());
        var calls = ElementCanvas.Draw(table, new Size(measurement.Size.Width, 742)).Calls;

        Assert.Equal((Fit.Full, 100.0), (measurement.Fit, measurement.Size.Width));
        Assert.Equal(100, calls[0].Width);
    }

    [Fact]
    public void ABandMovesToTheNextPageWhole()
    {
        var table = Tables.Of(
            [Fixed(100), Fixed(100)],
            [Cell(Probe(10, 50)), Cell(Probe(10, 50)), Cell(Probe(10, 10), 1, 2), Cell(Probe(10, 30)), Cell(Probe(10, 30))]);
        var space = new Size(200, 100);

        var (first, firstCalls) = ElementCanvas.Draw(table, space);
        var (second, secondCalls) = ElementCanvas.Draw(table, space);

        Assert.Equal((Fit.Partial, new Size(200, 50), "Table"), (first.Fit, first.Size, first.Source.Path));
        Assert.Equal(2, firstCalls.Count);
        Assert.Equal((Fit.Full, new Size(200, 60)), (second.Fit, second.Size));
        Assert.Equal(3, secondCalls.Count);
        Assert.Equal(60, secondCalls[0].Height);
    }

    // The rows are 0.1 and 0.1 + (0.3 - 0.2), which add up to a little more or less than 0.3.
    [Fact]
    public void ABandThatFillsTheSpaceExactlyStaysOnIt()
    {
        var table = Tables.Of([Fixed(100), Fixed(100)], [Cell(Probe(10, 0.3), 1, 2), Cell(Probe(10, 0.1)), Cell(Probe(10, 0.1))]);

        Assert.Equal(Fit.Full, table.Measure(new Size(200, 0.3), Page()).Fit);
    }

    [Fact]
    public void ABandTallerThanTheSpaceIsNoneAsTheFirst()
    {
        var table = Tables.Of([Fixed(100), Fixed(100)], [Cell(Probe(10, 120), 1, 2), Cell(Probe(10, 10)), Cell(Probe(10, 10))]);

        var measurement = table.Measure(new Size(200, 100), Page());

        Assert.Equal((Fit.None, "Table > Row 1"), (measurement.Fit, measurement.Source.Path));
        Assert.Equal("rows 1 to 2 are held together by a row span and need 120 pt, and the space is 100 pt.", measurement.Reason);
    }

    [Fact]
    public void ItSatisfiesTheElementContract()
    {
        ElementContract.Check(Lines, Space, new Size(200, 95), new Size(495, 15));
    }

    /// <summary>
    /// Ten rows of blocks 30, 50 and 100 wide, of 2 lines of 10. Row 3's first cell spans two columns, and row 5's spans
    /// rows 5 to 7, so rows 6 and 7 have two cells.
    /// </summary>
    private static Table Lines() => Tables.Of(
        [Fixed(40), Flex(1), Flex(2)],
        Enumerable.Range(1, 10).SelectMany(row => row switch
        {
            3 => new[] { Cell(Block("A", 30), 2), Cell(Block("C", 100)) },
            5 => [Cell(Block("A", 30), 1, 3), Cell(Block("B", 50)), Cell(Block("C", 100))],
            6 or 7 => [Cell(Block("B", 50)), Cell(Block("C", 100))],
            _ => [Cell(Block("A", 30)), Cell(Block("B", 50)), Cell(Block("C", 100))],
        }));

    private static IEnumerable<(double X, double Y, double Width, double Height)> Rectangles(List<CanvasCall> calls) =>
        calls.Select(call => (call.X, call.Y, call.Width, call.Height));

    private static SplittingBlock Block(string name, double width) => new(name, width, 10, 2, Blue);

    private static TableCell Cell(Element content, int columnSpan = 1, int rowSpan = 1) => new(content, columnSpan, rowSpan);

    private static SpaceProbe Probe(double width, double height) => new("Probe", width, height, Blue);

    private static TableColumn Fixed(double width) => new(RowItemKind.Fixed, width);

    private static TableColumn Flex(double weight) => new(RowItemKind.Flex, weight);

    private static PageContext Page() => new(1, 1, isRenderPass: true);
}
