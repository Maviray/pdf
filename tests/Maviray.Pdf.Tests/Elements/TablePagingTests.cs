using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Elements;

// A table across pages (spec TB-05): rows follow while each fits fully, a row that doesn't moves to the next page, and
// the first row on a page splits inside. Pages are 595 × 842 with margins of 50, so the content starts at (50, 50).
public sealed class TablePagingTests
{
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly Size Space = new(495, 742);

    [Fact]
    public void ARowThatDoesntFitMovesToTheNextPage()
    {
        var table = Tables.Of([Fixed(100)], Enumerable.Range(0, 10).Select(_ => (Element)Probe(10, 100)));

        var (first, firstCalls) = ElementCanvas.Draw(table, Space);
        var (second, secondCalls) = ElementCanvas.Draw(table, Space);

        Assert.Equal((Fit.Partial, new Size(100, 700), "Table"), (first.Fit, first.Size, first.Source.Path));
        Assert.Equal(7, firstCalls.Count);
        Assert.Equal((Fit.Full, new Size(100, 300)), (second.Fit, second.Size));
        Assert.Equal([0.0, 100, 200], secondCalls.Select(call => call.Y));
    }

    // 0.1 + 0.1 + 0.1 is a little more than 0.3, and the tolerance of L-03 keeps the third row on the page.
    [Fact]
    public void RowsThatFillTheSpaceExactlyStayOnIt()
    {
        var table = Tables.Of([Fixed(100)], [Probe(10, 0.1), Probe(10, 0.1), Probe(10, 0.1)]);

        Assert.Equal(Fit.Full, table.Measure(new Size(495, 0.3), Page()).Fit);
    }

    [Fact]
    public void TheFirstRowOnAPageSplitsInside()
    {
        var table = Tables.Of(
            [Fixed(100), Fixed(100)],
            [Probe(10, 20), new SplittingBlock("Long", 100, 10, 100, Blue), Probe(10, 10), Probe(10, 10)]);

        var measurement = table.Measure(Space, Page());
        var path = measurement.Source.Path;
        var pages = Generate(table);

        Assert.Equal((Fit.Partial, new Size(200, 740), "Table > Row 1 > Cell 2 > Long"), (measurement.Fit, measurement.Size, path));
        Assert.Equal(2, pages.Count);
        Assert.Equal(740, pages[0][0].Height);
        Assert.Equal(74, pages[0].Count(call => call.X == 150));
        var above = pages[1].Where(call => call.Y < 310).ToList();
        Assert.Equal(26, above.Count);
        Assert.All(above, call => Assert.Equal(150, call.X));
        Assert.Equal([(50.0, 310.0), (150, 310)], pages[1].Where(call => call.Y >= 310).Select(call => (call.X, call.Y)));
    }

    [Fact]
    public void ARowAfterOthersMovesWholeThoughItCouldSplit()
    {
        var table = Tables.Of([Fixed(100)], [Probe(10, 700), new SplittingBlock("Long", 100, 10, 100, Blue)]);

        var measurement = table.Measure(Space, Page());

        Assert.Equal((Fit.Partial, new Size(100, 700), "Table"), (measurement.Fit, measurement.Size, measurement.Source.Path));
    }

    // TB-05, as the API's docs say: the first row on a page splits, even when it is shorter than a page (P2.6 review).
    [Fact]
    public void AFirstRowShorterThanAPageSplitsAtTheFoot()
    {
        var table = Tables.Of([Fixed(100)], [new SplittingBlock("Lines", 100, 10, 10, Blue)]);
        var content = new Column([new FixedBlock("Top", 495, 700, Blue), table], 0);

        var pages = Generate(content);

        Assert.Equal([1 + 4, 6], pages.Select(calls => calls.Count));
    }

    [Fact]
    public void AFirstRowThatPlacesNothingIsNone()
    {
        var table = Tables.Of([Fixed(100), Fixed(100)], [Probe(10, 10), new FixedBlock("Big", 100, 800, Blue)]);

        var measurement = table.Measure(Space, Page());

        Assert.Equal((Fit.None, "Table > Row 1 > Cell 2 > Big"), (measurement.Fit, measurement.Source.Path));
    }

    [Fact]
    public void ATableWhoseFirstRowDoesntFitMovesWhole()
    {
        var table = Tables.Of([Fixed(100)], [Probe(10, 700), Probe(10, 10)]);
        var content = new Column([new FixedBlock("Block", 495, 100, Blue), table], 0);

        var pages = Generate(content);

        Assert.Equal(2, pages.Count);
        Assert.Single(pages[0]);
        Assert.Equal([50.0, 750], pages[1].Select(call => call.Y));
    }

    [Fact]
    public void OnAnEmptyPageTheErrorNamesTheCell()
    {
        var cells = Enumerable.Range(0, 6).Select(_ => (Element)Probe(10, 10)).Append(new FixedBlock("Big", 10, 800, Blue));
        var table = Tables.Of([Flex(1), Flex(1), Flex(1)], cells);

        var error = Assert.Throws<LayoutException>(() => Generate(table));

        Assert.Equal("Page 2 > Content > Table > Row 3 > Cell 1 > Big: it can never fit. The space is 165 × 742 pt, and it needs 10 × 800 pt.", error.Message);
    }

    // The widths don't depend on where the table is: the tall cell counts though it doesn't fit on this page (P2.6 review).
    [Fact]
    public void AtAnInfiniteWidthACellTallerThanTheSpaceCounts()
    {
        var table = Tables.Of([Flex(1)], [new FixedBlock("Small", 100, 10, Blue), new FixedBlock("Tall", 300, 800, Blue)]);

        var measurement = table.Measure(new Size(double.PositiveInfinity, 742), Page());

        Assert.Equal((Fit.Partial, new Size(300, 10)), (measurement.Fit, measurement.Size));
    }

    // 35 pt are left beside the notes at the foot of page 1, and the Row draws at its height of 10. Counting only the cells
    // that fit there made the table 50 wide, so Wide couldn't fit on page 2 (P2.6 review).
    [Fact]
    public void InAnAutoItemAtThePageFootEveryCellCounts()
    {
        var table = Tables.Of([Flex(1)], [new FixedBlock("Narrow", 50, 10, Blue), new FixedBlock("Wide", 200, 30, Blue)]);
        var row = new Row([new RowItem(RowItemKind.Auto, 0, table), new RowItem(RowItemKind.Flex, 1, Probe(10, 10))], 0);
        var content = new Column([new FixedBlock("Top", 495, 707, Blue), row], 0);

        var pages = Generate(content);

        Assert.Equal(2, pages.Count);
        Assert.Equal((250.0, 295.0), (pages[0][^1].X, pages[0][^1].Width));
        Assert.Equal(new CanvasCall("Rectangle", 50, 50, 200, 30, Blue), Assert.Single(pages[1]));
    }

    [Fact]
    public void ACellThatCantFitItsColumnFailsWithItsPath()
    {
        var table = Tables.Of([Fixed(495), Flex(1)], [Probe(10, 10), new FixedBlock("Wide", 10, 10, Blue)]);

        var error = Assert.Throws<LayoutException>(() => Generate(table));

        Assert.Equal("Page 1 > Content > Table > Row 1 > Cell 2 > Wide", error.ElementPath);
    }

    // Wide has finished by page 2, and a finished block measures 0 wide, so measuring afresh there would make the table
    // 20 wide and move Long to x 70.
    [Fact]
    public void InAnAutoItemItKeepsItsWidthOnLaterPages()
    {
        var cells = Enumerable.Range(0, 10).Select(_ => (Element)Probe(20, 10)).Prepend(new SplittingBlock("Wide", 100, 10, 70, Blue));
        var table = Tables.Of([Flex(1)], cells);
        var row = new Row(
            [new RowItem(RowItemKind.Auto, 0, table), new RowItem(RowItemKind.Flex, 1, new SplittingBlock("Long", 100, 10, 100, Blue))],
            0);

        var pages = Generate(row);

        Assert.Equal(2, pages.Count);
        var probes = pages[1].Where(call => call.X == 50).ToList();
        Assert.Equal(6, probes.Count);
        Assert.All(probes, call => Assert.Equal(100, call.Width));
        Assert.Equal(26, pages[1].Count(call => call.X == 150));
        Assert.Equal(6 + 26, pages[1].Count);
    }

    [Fact]
    public void ItSatisfiesTheElementContract()
    {
        Size[] sizes = [Space, new(200, 95), new(495, 15)];

        ElementContract.Check(Lines, sizes);
        ElementContract.Check(() => Tables.Of([Flex(1), Flex(1)], Enumerable.Range(0, 5).Select(_ => (Element)Probe(10, 10))), sizes);
        ElementContract.Check(() => Tables.Of([Fixed(40), Flex(1)], Array.Empty<Element>()), sizes);
    }

    /// <summary>Three rows of blocks 30, 50 and 100 wide, of 1, 12 and 30 lines of 10.</summary>
    private static Table Lines() => Tables.Of(
        [Fixed(40), Flex(1), Flex(2)],
        Enumerable.Range(0, 3).SelectMany(_ => new Element[]
        {
            new SplittingBlock("A", 30, 10, 1, Blue),
            new SplittingBlock("B", 50, 10, 12, Blue),
            new SplittingBlock("C", 100, 10, 30, Blue),
        }));

    /// <summary>Each page's calls, with <paramref name="content"/> on pages of 595 × 842 with margins of 50.</summary>
    private static List<List<CanvasCall>> Generate(Element content)
    {
        var canvas = new RecordingCanvas();
        LayoutEngine.Generate([new PageSet(595, 842, new Margins(50, 50, 50, 50), null, null, content, null)], canvas);
        return [.. canvas.Pages.Select(page => page.Calls)];
    }

    private static SpaceProbe Probe(double width, double height) => new("Probe", width, height, Blue);

    private static TableColumn Fixed(double width) => new(RowItemKind.Fixed, width);

    private static TableColumn Flex(double weight) => new(RowItemKind.Flex, weight);

    private static PageContext Page() => new(1, 1, isRenderPass: true);
}
