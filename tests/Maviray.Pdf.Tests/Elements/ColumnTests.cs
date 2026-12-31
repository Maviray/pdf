using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Elements;

// Column (spec L-06). Pages through LayoutEngine are 595 x 842 with margins of 50 and no header or footer, so the
// content is 495 x 742 at (50, 50).
public sealed class ColumnTests
{
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly Size Space = new(495, 742);

    [Fact]
    public void ItemsStackWithSpacing()
    {
        var column = new Column([Block("A", 100, 50), Block("B", 100, 30), Block("C", 100, 20)], 10);

        var (measurement, calls) = ElementCanvas.Draw(column, Space);

        Assert.Equal((Fit.Full, new Size(100, 120)), (measurement.Fit, measurement.Size));
        Assert.Equal([0.0, 60, 100], calls.Select(call => call.Y));
    }

    [Fact]
    public void ItsWidthIsTheWidestItems()
    {
        var column = new Column([Block("A", 100, 10), Block("B", 300, 10), Block("C", 200, 10)], 0);

        Assert.Equal(300, ElementCanvas.Draw(column, Space).Measurement.Size.Width);
    }

    [Fact]
    public void ItSplitsAtTheFirstItemThatDoesntFitAndSpacingDoesntCarryOver()
    {
        // Six items of 100 with spacing 10 take 650 points; a seventh would end at 760, past 742.
        var canvas = Generate(new Column(Enumerable.Range(1, 8).Select(i => Block($"Block {i}", 100, 100)), 10));

        Assert.Equal(2, canvas.Pages.Count);
        Assert.Equal([50.0, 160, 270, 380, 490, 600], canvas.Pages[0].Calls.Select(call => call.Y));
        Assert.Equal([50.0, 160], canvas.Pages[1].Calls.Select(call => call.Y));
    }

    [Fact]
    public void ASplittingItemContinuesOnTheNextPage()
    {
        var canvas = Generate(new Column([Block("Tall", 100, 700), new SplittingBlock("Lines", 100, 10, 10, Blue)], 0));

        Assert.Equal(5, canvas.Pages[0].Calls.Count);
        Assert.Equal([50.0, 60, 70, 80, 90, 100], canvas.Pages[1].Calls.Select(call => call.Y));
    }

    [Fact]
    public void ItIsNoneOnlyWhenItsFirstRemainingItemIs()
    {
        var page = new PageContext(1, 1, isRenderPass: true);
        var alone = new Column([Block("Big", 100, 800)], 0);
        var after = new Column([Block("A", 100, 100), Block("Big", 100, 800)], 0);

        var none = alone.Measure(Space, page);
        var partial = after.Measure(Space, page);

        Assert.Equal((Fit.None, "Column > Item 1 > Big"), (none.Fit, none.Source.Path));
        Assert.Equal((Fit.Partial, new Size(100, 100), "Column"), (partial.Fit, partial.Size, partial.Source.Path));
    }

    [Fact]
    public void AnItemWithNoHeightTakesNoSpacing()
    {
        var column = new Column([Block("A", 100, 50), Block("Empty", 100, 0), Block("B", 100, 50)], 10);

        var (measurement, calls) = ElementCanvas.Draw(column, Space);

        Assert.Equal(110, measurement.Size.Height);
        Assert.Equal([0.0, 50, 60], calls.Select(call => call.Y));
    }

    [Fact]
    public void FinishedItemsNeverDrawAgain()
    {
        var canvas = Generate(new Column([Block("First", 100, 700), Block("Second", 200, 100)], 0));

        Assert.Equal([100.0], canvas.Pages[0].Calls.Select(call => call.Width));
        Assert.Equal([200.0], canvas.Pages[1].Calls.Select(call => call.Width));
    }

    [Fact]
    public void KeepsTheContract() => ElementContract.Check(
        () => new Column(
            [Block("A", 80, 100), new SplittingBlock("B", 100, 12, 30, Blue), new Column([Block("C", 90, 60), Block("D", 90, 0)], 3)],
            5),
        new Size(500, 700), new Size(100, 250), new Size(50, 5), new Size(0, 0));

    // Its first page is as wide as A, and the row is wider (#278).
    [Fact]
    public void ItKeepsTheContractWhereAWiderItemMovesOn() => ElementContract.Check(
        () => new Column([Block("A", 80, 100), new Row([new RowItem(RowItemKind.Fixed, 300, Block("B", 90, 60))], 0)], 5),
        new Size(500, 150), new Size(500, 100), new Size(300, 164));

    // At its own size, 2000 x 1000, the picture is higher than the page. Below A it is as wide as A, and fits.
    [Fact]
    public void APictureThatIsLargerThanThePageIsAsWideAsTheItemAboveIt()
    {
        var canvas = Generate(Auto(new Column([Block("A", 80, 100), Picture(2000, 1000)], 0)));

        Assert.Equal([(80.0, 100.0), (80.0, 40.0)], Assert.Single(canvas.Pages).Calls.Select(call => (call.Width, call.Height)));
    }

    // Nothing of the inner column fits in the 52 below A. As wide as A, its picture would fit, and its row wouldn't. On
    // the next page the picture is as wide as the row.
    [Fact]
    public void AColumnThatMovesOnMovesOnWhole()
    {
        var inner = new Column([Picture(200, 100), WideRow(60)], 0);

        var canvas = Generate(new Column([Block("Top", 80, 650), Auto(new Column([Block("A", 80, 40), inner], 0))], 0));

        Assert.Equal([650.0, 40], canvas.Pages[0].Calls.Select(call => call.Height));
        Assert.Equal([150.0, 60], canvas.Pages[1].Calls.Select(call => call.Height));
    }

    // The first row is too tall where 10 are left below A, so it moves on, and as wide as A it needn't fit. It must where
    // the column hasn't been asked in the whole space: on another page, in a higher space, once A is drawn, or reset.
    [Fact]
    public void ARowThatIsWiderThanTheColumnMovesOnOnlyWhereItDoesInTheWholeSpace()
    {
        var page = new PageContext(1, 1, isRenderPass: true);
        var narrow = new Size(80, 110);
        var column = new Column([Block("A", 80, 100), WideRow(60), Block("C", 80, 100), WideRow(5)], 0);

        Assert.Equal("Item 2", Thrown(narrow, page));
        Assert.Equal(new Size(80, 100), column.Measure(new Size(500, 110), page).Size);
        Assert.Equal(new Size(80, 100), column.Measure(narrow, page).Size);
        Assert.Equal("Item 2", Thrown(new Size(80, 120), page));
        Assert.Equal("Item 2", Thrown(narrow, new PageContext(1, 1, isRenderPass: true)));

        // The whole column fits here, so nothing may be left. Its last answer counts, also in a lower space.
        Assert.Equal(Fit.Full, column.Measure(new Size(500, 265), page).Fit);
        Assert.Equal("Item 2", Thrown(narrow, page));
        Assert.Equal(new Size(80, 100), column.Measure(new Size(500, 110), page).Size);
        Assert.Equal(new Size(80, 100), column.Measure(narrow, page).Size);

        var second = new PageContext(1, 1, isRenderPass: true);
        Assert.Equal(new Size(300, 160), column.Measure(new Size(500, 160), second).Size);
        Assert.True(column.Draw(new Size(500, 160), NullCanvas.Instance, second));
        Assert.Equal("Item 4", Thrown(narrow, second));

        // C and the last row fit in 105. Reset, the column is A and the first row again.
        Assert.Equal(new Size(300, 105), column.Measure(new Size(500, 110), second).Size);
        column.Reset();
        Assert.Equal("Item 2", Thrown(narrow, second));
        Assert.Equal(new Size(80, 100), column.Measure(new Size(500, 110), second).Size);
        Assert.Equal(new Size(80, 100), column.Measure(narrow, second).Size);

        string Thrown(Size space, PageContext on) =>
            Assert.Throws<LayoutException>(() => column.Measure(space, on)).ElementPath.Split(" > ")[2];
    }

    // A part of the first item fits in the whole space. Moving it on would leave a page with nothing.
    [Fact]
    public void AFirstItemThatIsWiderThanTheColumnIsNamed()
    {
        var page = new PageContext(1, 1, isRenderPass: true);
        var column = new Column([new Row([new RowItem(RowItemKind.Fixed, 300, new SplittingBlock("B", 100, 12, 30, Blue))], 0)], 0);

        Assert.Equal(Fit.Partial, column.Measure(new Size(500, 110), page).Fit);

        var error = Assert.Throws<LayoutException>(() => column.Measure(new Size(80, 110), page));
        Assert.Equal("Page 1 > Column > Item 1 > Row", error.ElementPath);
    }

    // The column has said that it fits in 30, where its block is 20 high. At an infinite width the block is 30 high, and the
    // row below it has no room. Moving the row on would lose it.
    [Fact]
    public void ARowOfAColumnThatSaidItFitsIsNamed()
    {
        var page = new PageContext(1, 1, isRenderPass: true);
        var column = new Column([new LowerWhereWider("Block", 40, 30, 300, 20, Blue), WideRow(10)], 0);

        Assert.Equal(Fit.Full, column.Measure(new Size(300, 742), page).Fit);
        Assert.Equal(Fit.Partial, column.Measure(new Size(double.PositiveInfinity, 30), page).Fit);

        var error = Assert.Throws<LayoutException>(() => column.Measure(new Size(40, 30), page));
        Assert.Equal("Page 1 > Column > Item 2 > Row", error.ElementPath);
    }

    // The column fits on page 1. On page 2 a block stands above its row.
    [Fact]
    public void AColumnThatFitOnOnePageMayStopOnTheNext()
    {
        var column = new Column([new ShowWhen(Block("A", 80, 100), page => page.Number == 2), WideRow(60)], 0);
        var second = new PageContext(2, 2, isRenderPass: true);

        Assert.Equal(Fit.Full, column.Measure(new Size(500, 110), new PageContext(1, 2, isRenderPass: true)).Fit);
        Assert.Equal(Fit.Partial, column.Measure(new Size(500, 110), second).Fit);

        Assert.Equal(new Size(80, 100), column.Measure(new Size(80, 110), second).Size);
    }

    [Fact]
    public void AnEmptyColumnKeepsTheContract() => ElementContract.Check(() => new Column([], 0), new Size(100, 100), new Size(0, 0));

    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void RefusesBadSpacing(double spacing) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Column([Block("A", 1, 1)], spacing));

    private static Row Auto(Element element) => new([new RowItem(RowItemKind.Auto, 0, element)], 0);

    private static ImageElement Picture(int width, int height) =>
        new(RasterImage.Read(new TestJpegBuilder().Jfif(1, 72, 72).Tables().Frame(width, height).Scan(1).End().Build()), ImageFit.Width);

    private static Row WideRow(double height) => new([new RowItem(RowItemKind.Fixed, 300, Block("B", 90, height))], 0);

    private static FixedBlock Block(string name, double width, double height) => new(name, width, height, Blue);

    private static RecordingCanvas Generate(Element content)
    {
        var canvas = new RecordingCanvas();
        LayoutEngine.Generate([new PageSet(595, 842, new Margins(50, 50, 50, 50), null, null, content, null)], canvas);
        return canvas;
    }
}
