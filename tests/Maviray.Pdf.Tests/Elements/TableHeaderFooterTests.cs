using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Text;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Elements;

// A table's header and footer rows (spec TB-03, TB-05). Pages are 595 × 842 with margins of 50, so the content starts at
// (50, 50). Header cells are red, body cells blue and footer cells green.
public sealed class TableHeaderFooterTests
{
    private static readonly RgbColor Red = new(1, 0, 0);
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly RgbColor Green = new(0, 1, 0);
    private static readonly Size Space = new(495, 742);

    // 742 - 40 - 22 leaves 680 for rows: 34 on page 1, and the last 6 on page 2.
    [Fact]
    public void HeaderAndFooterRowsAreOnEveryPage()
    {
        var table = new Table([Fixed(100)], [Cell(Probe(10, 40, Red))], Rows(40, 20), [Cell(Probe(10, 22, Green))]);

        var measurement = table.Measure(Space, Page());
        var pages = Generate(new Table([Fixed(100)], [Cell(Probe(10, 40, Red))], Rows(40, 20), [Cell(Probe(10, 22, Green))]));

        Assert.Equal((Fit.Partial, new Size(100, 742), "Table"), (measurement.Fit, measurement.Size, measurement.Source.Path));
        Assert.Equal(2, pages.Count);
        Assert.Equal(Call(50, 50, 100, 40, Red), pages[0][0]);
        Assert.Equal(34, pages[0].Count(call => call.Color == Blue));
        Assert.Equal(Call(50, 770, 100, 22, Green), pages[0][^1]);
        Assert.Equal(Call(50, 50, 100, 40, Red), pages[1][0]);
        Assert.Equal(6, pages[1].Count(call => call.Color == Blue));
        Assert.Equal(Call(50, 210, 100, 22, Green), pages[1][^1]);
    }

    // The turned wrap fills a bounded height, so the row below it has no room there. Its own height is 30 (#285).
    [Fact]
    public void WhereContentKeepsItsHeightsTheRowsOfAHeaderKeepTheirs()
    {
        var turned = new QuarterTurn(left: true, new Wrap([Probe(30, 10, Red)], 0, 0, TextAlignment.Left, VerticalAlignment.Top));
        var section = new TableSection("Header", new TableColumns([Fixed(100)]), [Cell(turned), Cell(Probe(10, 20, Red))]);

        var ordinary = section.Measure(new Size(100, 50), Page());
        var own = section.Measure(new Size(100, 50), Page().KeepingOwnHeights());

        Assert.Equal(Fit.Partial, ordinary.Fit);
        Assert.Equal((Fit.Full, new Size(100, 50)), (own.Fit, own.Size));
    }

    // Header and footer cells hold content that draws a part of itself at a time, as text does, so the table resets them
    // after each draw, and they draw whole again on the next page.
    [Fact]
    public void HeaderAndFooterRowsDrawWholeAgainOnTheNextPage()
    {
        var table = new Table(
            [Fixed(100)],
            [Cell(new SplittingBlock("Head", 100, 20, 2, Red))],
            Rows(40, 20),
            [Cell(new SplittingBlock("Foot", 100, 11, 2, Green))]);

        var pages = Generate(table);

        Assert.Equal([50.0, 70], pages[1].Where(call => call.Color == Red).Select(call => call.Y));
        Assert.Equal([210.0, 221], pages[1].Where(call => call.Color == Green).Select(call => call.Y));
    }

    [Fact]
    public void AHeaderIsNeverAlone()
    {
        var table = new Table([Fixed(100)], [Cell(Probe(10, 40, Red))], Rows(3, 30), []);
        var content = new Column([new FixedBlock("Top", 495, 680, Blue), table], 0);

        var pages = Generate(content);

        Assert.DoesNotContain(pages[0], call => call.Color == Red);
        Assert.Equal(50, Assert.Single(pages[1], call => call.Color == Red).Y);
        Assert.Equal([90.0, 120, 150], pages[1].Where(call => call.Color == Blue).Select(call => call.Y));
    }

    [Fact]
    public void AFirstRowSplitsBetweenTheHeaderAndTheFooter()
    {
        var table = new Table(
            [Fixed(100)],
            [Cell(Probe(10, 40, Red))],
            [Cell(new SplittingBlock("Long", 100, 10, 100, Blue))],
            [Cell(Probe(10, 22, Green))]);

        var pages = Generate(table);

        Assert.Equal(2, pages.Count);
        Assert.Equal([(Red, 1), (Blue, 68), (Green, 1)], Runs(pages[0]));
        Assert.Equal(770, pages[0][^1].Y);
        Assert.Equal([(Red, 1), (Blue, 32), (Green, 1)], Runs(pages[1]));
        Assert.Equal(410, pages[1][^1].Y);
    }

    [Fact]
    public void ATableWithoutBodyRowsDrawsItsHeaderAndFooterOnce()
    {
        var table = new Table([Fixed(100)], [Cell(Probe(10, 40, Red))], [], [Cell(Probe(10, 22, Green))]);

        var (measurement, calls) = ElementCanvas.Draw(table, Space);
        var again = new Table([Fixed(100)], [Cell(Probe(10, 40, Red))], [], [Cell(Probe(10, 22, Green))]);

        Assert.Equal((Fit.Full, new Size(100, 62)), (measurement.Fit, measurement.Size));
        Assert.Equal([Call(0, 0, 100, 40, Red), Call(0, 40, 100, 22, Green)], calls);
        Assert.True(again.Draw(Space, NullCanvas.Instance, Page()));
    }

    [Fact]
    public void HeaderRowsSpanToo()
    {
        var table = new Table(
            [Fixed(100), Fixed(100)],
            [Cell(Probe(10, 20, Red), 2), Cell(Probe(10, 10, Red)), Cell(Probe(10, 10, Red))],
            [Cell(Probe(10, 10, Blue)), Cell(Probe(10, 10, Blue))],
            []);

        var (measurement, calls) = ElementCanvas.Draw(table, Space);

        Assert.Equal((Fit.Full, new Size(200, 40)), (measurement.Fit, measurement.Size));
        Assert.Equal(
            [(0.0, 0.0, 200.0, 20.0), (0, 20, 100, 10), (100, 20, 100, 10), (0, 30, 100, 10), (100, 30, 100, 10)],
            calls.Select(call => (call.X, call.Y, call.Width, call.Height)));
    }

    [Fact]
    public void ASectionsRowSpanEndsAtItsOwnLastRow()
    {
        var table = new Table(
            [Fixed(100)],
            [Cell(Probe(10, 10, Red), 1, 3)],
            [Cell(Probe(10, 20, Blue)), Cell(Probe(10, 20, Blue))],
            [Cell(Probe(10, 10, Green), 1, 2)]);

        var (measurement, calls) = ElementCanvas.Draw(table, Space);

        Assert.Equal((Fit.Full, new Size(100, 60)), (measurement.Fit, measurement.Size));
        Assert.Equal([(0.0, 10.0), (10, 20), (30, 20), (50, 10)], calls.Select(call => (call.Y, call.Height)));
    }

    [Fact]
    public void AtAnInfiniteWidthHeaderAndFooterCellsCount()
    {
        var table = new Table([Flex(1)], [Cell(Probe(60, 10, Red))], [Cell(Probe(20, 10, Blue))], [Cell(Probe(80, 10, Green))]);

        var measurement = table.Measure(new Size(double.PositiveInfinity, 742), Page());

        Assert.Equal((Fit.Full, new Size(80, 30)), (measurement.Fit, measurement.Size));
    }

    // Wide has finished by page 2, so the header's 60 would make the table 60 wide there, and move Long to x 110.
    [Fact]
    public void InAnAutoItemTheHeaderKeepsTheTablesWidth()
    {
        var rows = Enumerable.Range(0, 10).Select(_ => Cell(Probe(20, 10, Blue))).Prepend(Cell(new SplittingBlock("Wide", 100, 10, 70, Blue)));
        var table = new Table([Flex(1)], [Cell(Probe(60, 10, Red))], rows, []);
        var row = new Row(
            [new RowItem(RowItemKind.Auto, 0, table), new RowItem(RowItemKind.Flex, 1, new SplittingBlock("Long", 100, 10, 100, Green))],
            0);

        var pages = Generate(row);

        Assert.Equal(2, pages.Count);
        Assert.All(pages[1].Where(call => call.Color != Green), call => Assert.Equal(100, call.Width));
        Assert.Contains(pages[1], call => call.Color == Red);
        Assert.All(pages[1].Where(call => call.Color == Green), call => Assert.Equal(150, call.X));
    }

    [Fact]
    public void ItShowsAPageCountInAHeaderOrFooterCell()
    {
        var inHeader = new Table([Fixed(100)], [Cell(new PageCountBlock("Count", _ => 10))], [Cell(Probe(10, 10, Blue))], []);
        var inFooter = new Table([Fixed(100)], [], [Cell(Probe(10, 10, Blue))], [Cell(new PageCountBlock("Count", _ => 10))]);
        var neither = new Table([Fixed(100)], [Cell(Probe(10, 10, Red))], [Cell(Probe(10, 10, Blue))], [Cell(Probe(10, 10, Green))]);

        Assert.True(inHeader.ShowsPageCount);
        Assert.True(inFooter.ShowsPageCount);
        Assert.False(neither.ShowsPageCount);
    }

    [Fact]
    public void ItSatisfiesTheElementContract()
    {
        Size[] sizes = [Space, new(200, 95), new(495, 15)];

        ElementContract.Check(Lines, sizes);
        ElementContract.Check(() => new Table([Fixed(40), Flex(1)], [Cell(Line("H", 30)), Cell(Line("H", 30))], [], []), sizes);
    }

    /// <summary>
    /// Ten rows of blocks 30, 50 and 100 wide, of 2 lines of 10, under two header rows and over one footer row of 1 line.
    /// Row 3's first cell spans two columns, and so does the header's, and row 5's spans rows 5 to 7.
    /// </summary>
    private static Table Lines() => new(
        [Fixed(40), Flex(1), Flex(2)],
        [Cell(Line("H", 30), 2), Cell(Line("H", 100)), Cell(Line("H", 30)), Cell(Line("H", 50)), Cell(Line("H", 100))],
        Enumerable.Range(1, 10).SelectMany(row => row switch
        {
            3 => new[] { Cell(Block("A", 30), 2), Cell(Block("C", 100)) },
            5 => [Cell(Block("A", 30), 1, 3), Cell(Block("B", 50)), Cell(Block("C", 100))],
            6 or 7 => [Cell(Block("B", 50)), Cell(Block("C", 100))],
            _ => [Cell(Block("A", 30)), Cell(Block("B", 50)), Cell(Block("C", 100))],
        }),
        [Cell(Line("F", 30)), Cell(Line("F", 50)), Cell(Line("F", 100))]);

    /// <summary>The colour of each run of calls, and its length.</summary>
    private static List<(DeviceColor?, int)> Runs(List<CanvasCall> calls)
    {
        var runs = new List<(DeviceColor?, int)>();
        foreach (var call in calls)
        {
            if (runs.Count > 0 && runs[^1].Item1 == call.Color)
            {
                runs[^1] = (call.Color, runs[^1].Item2 + 1);
            }
            else
            {
                runs.Add((call.Color, 1));
            }
        }

        return runs;
    }

    private static IEnumerable<TableCell> Rows(int count, double height) =>
        Enumerable.Range(0, count).Select(_ => Cell(Probe(10, height, Blue)));

    /// <summary>Each page's calls, with <paramref name="content"/> on pages of 595 × 842 with margins of 50.</summary>
    private static List<List<CanvasCall>> Generate(Element content)
    {
        var canvas = new RecordingCanvas();
        LayoutEngine.Generate([new PageSet(595, 842, new Margins(50, 50, 50, 50), null, null, content, null)], canvas);
        return [.. canvas.Pages.Select(page => page.Calls)];
    }

    private static CanvasCall Call(double x, double y, double width, double height, RgbColor color) => new("Rectangle", x, y, width, height, color);

    private static SplittingBlock Block(string name, double width) => new(name, width, 10, 2, Blue);

    private static SplittingBlock Line(string name, double width) => new(name, width, 10, 1, Red);

    private static TableCell Cell(Element content, int columnSpan = 1, int rowSpan = 1) => new(content, columnSpan, rowSpan);

    private static SpaceProbe Probe(double width, double height, RgbColor color) => new("Probe", width, height, color);

    private static TableColumn Fixed(double width) => new(RowItemKind.Fixed, width);

    private static TableColumn Flex(double weight) => new(RowItemKind.Flex, weight);

    private static PageContext Page() => new(1, 1, isRenderPass: true);
}
