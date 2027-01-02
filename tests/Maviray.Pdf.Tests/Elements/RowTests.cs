using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Elements;

// Row (spec L-06). A SpaceProbe draws the whole space it is given, so its rectangle shows an item's x, width and height.
public sealed class RowTests
{
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly Size Space = new(495, 742);

    [Fact]
    public void FixedThenAutoThenFlex()
    {
        var row = new Row(
            [Fixed(100, Probe(10, 20)), Auto(Probe(60, 20)), Flex(1, Probe(10, 20)), Flex(3, Probe(10, 20))],
            5);

        var (measurement, calls) = ElementCanvas.Draw(row, Space);

        Assert.Equal((Fit.Full, new Size(495, 20)), (measurement.Fit, measurement.Size));
        Assert.Equal([(0.0, 100.0), (105, 60), (170, 80), (255, 240)], calls.Select(call => (call.X, call.Width)));
    }

    [Fact]
    public void ItemsAreNamedByKindAndPosition()
    {
        var row = new Row([Fixed(50, Probe(10, 10)), Flex(1, new FixedBlock("Big", 10, 800, Blue))], 0);

        var measurement = row.Measure(Space, Page());

        Assert.Equal((Fit.None, "Row > Flex 2 > Big"), (measurement.Fit, measurement.Source.Path));
    }

    [Fact]
    public void ItsHeightIsTheTallestItemsAndEveryItemIsDrawnAtIt()
    {
        var row = new Row([Fixed(50, Probe(50, 30)), Flex(1, Probe(10, 10)), Fixed(2, Probe(2, 0))], 0);

        var (measurement, calls) = ElementCanvas.Draw(row, Space);

        Assert.Equal(30, measurement.Size.Height);
        Assert.All(calls, call => Assert.Equal(30, call.Height));
    }

    [Fact]
    public void AnItemFinishedEarlierDrawsNothingAndItemsKeepTheirPlaces()
    {
        // The first item ends on page 1; the second runs on to page 2, where the row is only its height.
        var row = new Row(
            [Fixed(100, new SplittingBlock("Short", 100, 10, 3, Blue)), Fixed(100, new SplittingBlock("Long", 100, 10, 100, Blue))],
            0);
        var canvas = new RecordingCanvas();

        LayoutEngine.Generate([new PageSet(595, 842, new Margins(50, 50, 50, 50), null, null, row, null)], canvas);

        Assert.Equal(2, canvas.Pages.Count);
        Assert.Equal(3 + 74, canvas.Pages[0].Calls.Count);
        Assert.All(canvas.Pages[1].Calls, call => Assert.Equal(150, call.X));
        Assert.Equal(26, canvas.Pages[1].Calls.Count);
    }

    // A finished auto item measures 0 wide, so without the widths of the first draw, the flex item would move left.
    [Fact]
    public void AFinishedAutoItemKeepsItsWidthOnLaterPages()
    {
        var row = new Row([Auto(new SplittingBlock("Short", 60, 10, 3, Blue)), Flex(1, new SplittingBlock("Long", 100, 10, 100, Blue))], 0);
        var canvas = new RecordingCanvas();

        LayoutEngine.Generate([new PageSet(595, 842, new Margins(50, 50, 50, 50), null, null, row, null)], canvas);

        Assert.All(canvas.Pages[1].Calls, call => Assert.Equal(110, call.X));
    }

    // At an infinite width, a Row of flex items reports the width at which each item gets its own width at least.
    [Fact]
    public void AnAutoRowOfFlexItemsFitsAtTheWidthItReports()
    {
        var inner = new Row([Flex(1, new FixedBlock("Wide", 100, 10, Blue)), Flex(1, new FixedBlock("Narrow", 20, 10, Blue))], 0);
        var row = new Row([Auto(inner), Flex(1, Probe(10, 10))], 0);

        var atInfinity = inner.Measure(new Size(double.PositiveInfinity, 100), Page());
        var canvas = new RecordingCanvas();
        LayoutEngine.Generate([new PageSet(595, 842, new Margins(50, 50, 50, 50), null, null, row, null)], canvas);

        Assert.Equal(200, atInfinity.Size.Width);
        Assert.Single(canvas.Pages);
    }

    // An unfinished auto item is measured afresh on every page, so one that needs more width later gets it.
    [Fact]
    public void AnUnfinishedAutoItemMayWidenOnALaterPage()
    {
        var auto = new Column([new FixedBlock("Tall", 50, 700, Blue), new FixedBlock("Wider", 100, 100, Blue)], 0);
        var row = new Row([Auto(auto), Flex(1, new SplittingBlock("Long", 100, 10, 100, Blue))], 0);
        var canvas = new RecordingCanvas();

        LayoutEngine.Generate([new PageSet(595, 842, new Margins(50, 50, 50, 50), null, null, row, null)], canvas);

        Assert.Equal(2, canvas.Pages.Count);
    }

    // Drawn at its measured width, as an Align draws it, a Row of auto items keeps its places when one finishes.
    [Fact]
    public void AFinishedAutoItemKeepsItsWidthUnderAnAlign()
    {
        var row = new Row([Auto(new SplittingBlock("Short", 60, 10, 3, Blue)), Auto(new SplittingBlock("Long", 100, 10, 100, Blue))], 5);
        var canvas = new RecordingCanvas();

        LayoutEngine.Generate([new PageSet(595, 842, new Margins(50, 50, 50, 50), null, null, new Align(HorizontalAlignment.Left, null, row), null)], canvas);

        Assert.All(canvas.Pages[1].Calls, call => Assert.Equal(115, call.X));
    }

    // On page 2 the side is finished, and one line of 10 is left. The inner row measures the side again at an infinite
    // width, and it doesn't fit in the 10 that the column gives the item there (#280).
    [Fact]
    public void AFinishedItemHigherThanTheRestLosesNothing()
    {
        var inner = new Row([Flex(1, new SplittingBlock("Lines", 40, 10, 75, Blue)), Flex(1, new FixedBlock("Side", 40, 100, Blue))], 0);

        var canvas = Generate(new Column([new Row([Auto(inner)], 0), new FixedBlock("Next", 20, 20, Blue)], 0));

        Assert.Equal(2, canvas.Pages.Count);
        Assert.Equal([(50.0, 40.0, 10.0), (60, 20, 20)], canvas.Pages[1].Calls.Select(call => (call.Y, call.Width, call.Height)));
    }

    // The block is lower where it is wider, as a table is that goes on over a page. At an infinite width the column needs 40.
    // As wide as its second item it needs 30, where that item would find no room if the width were measured again.
    [Fact]
    public void TheRowIsAsHighAsItsAutoWidthsNeed()
    {
        var canvas = Generate(new Column([new Row([Auto(LowerThenWide())], 0), new FixedBlock("Next", 20, 20, Blue)], 0));

        Assert.Equal([(50.0, 20.0), (70, 10), (90, 20)], Assert.Single(canvas.Pages).Calls.Select(call => (call.Y, call.Height)));
    }

    // Here the first item gives the width, in the 30 too, so the row needs no more than its content. The flex item isn't
    // measured for a width.
    [Fact]
    public void TheRowIsNoHigherThanItsContentWhereItsWidthsStay()
    {
        var column = new Column([new FixedBlock("Wide", 100, 10, Blue), new LowerWhereWider("Block", 40, 30, 100, 20, Blue)], 0);

        var measurement = new Row([Auto(column), Flex(1, new FixedBlock("Flex", 10, 5, Blue))], 0).Measure(new Size(300, 700), Page());

        Assert.Equal((Fit.Full, new Size(300, 30)), (measurement.Fit, measurement.Size));
    }

    // L-03: at the size it measured, and in every height between that and the space it had, a row answers the same. Whatever
    // was measured before makes no difference.
    [Theory]
    [InlineData(400)]
    [InlineData(double.PositiveInfinity)]
    public void ARowAnswersTheSameAtItsOwnSize(double width)
    {
        var inner = new Row([Auto(LowerThenWide()), Flex(1, new LowerWhereWider("Flex", 10, 35, 200, 5, Blue))], 5);
        var row = new Row([Auto(new Column([inner, new FixedBlock("Wider", 250, 10, Blue)], 0)), Auto(LowerThenWide())], 5);
        for (var height = 100; height >= 40; height--)
        {
            var measurement = row.Measure(new Size(width, height), Page());
            for (var lower = height; lower >= measurement.Size.Height; lower--)
            {
                var again = row.Measure(new Size(width, lower), Page());
                Assert.Equal((height, lower, measurement.Fit, measurement.Size), (height, lower, again.Fit, again.Size));
            }
        }
    }

    // In the 20 that it needs, it fits nothing at an infinite width, and nothing is as wide as it is.
    [Fact]
    public void AnAutoItemWithoutWidthKeepsTheHeightItFitsIn()
    {
        var row = new Row([Auto(new LowerWhereWider("Line", 0, 30, 0, 20, Blue))], 0);

        Assert.Equal(new Size(0, 30), row.Measure(new Size(300, 700), Page()).Size);
    }

    // In the 10 that its block needs, the picture's place has no height and so no width, and the row in it throws.
    [Fact]
    public void AnAutoItemThatThrowsInTheLowerHeightKeepsTheHigherOne()
    {
        var picture = new AspectRatio(1, new Row([new RowItem(RowItemKind.Fixed, 20, new FixedBlock("Picture", 20, 10, Blue))], 0));
        var row = new Row([Auto(new Column([new FixedBlock("Wide", 100, 10, Blue), picture], 0))], 0);

        var measurement = row.Measure(new Size(300, 60), Page());

        Assert.Equal((Fit.Partial, new Size(100, 60)), (measurement.Fit, measurement.Size));
    }

    // The side is higher than page 2 has room for. It still counts for the width, so what is beside it stays where it was.
    [Fact]
    public void AFinishedFlexItemNeedntFitAtInfiniteWidth()
    {
        var row = new Row([Flex(1, new SplittingBlock("Lines", 40, 10, 75, Blue)), Flex(1, new FixedBlock("Side", 60, 700, Blue))], 0);
        Assert.True(row.Draw(new Size(120, 742), NullCanvas.Instance, Page()));

        var measurement = row.Measure(new Size(double.PositiveInfinity, 600), Page());

        Assert.Equal((Fit.Full, new Size(120, 10)), (measurement.Fit, measurement.Size));
        row.Reset();
        Assert.Equal(Fit.None, row.Measure(new Size(double.PositiveInfinity, 600), Page()).Fit);
    }

    // The side was drawn 200 wide and 60 high. At an infinite width it would be 100 high, more than where it was drawn, so it
    // counts for no width. The lines still go on.
    [Fact]
    public void AFinishedFlexItemThatDoesntFitWhereItWasDrawnStopsNothing()
    {
        var side = new LowerWhereWider("Side", 60, 100, 200, 60, Blue);
        var row = new Row([Flex(1, new SplittingBlock("Lines", 40, 10, 7, Blue)), Flex(1, side)], 0);
        Assert.True(row.Draw(new Size(400, 60), NullCanvas.Instance, Page()));

        var measurement = row.Measure(new Size(double.PositiveInfinity, 600), Page());

        Assert.Equal((Fit.Full, new Size(80, 10)), (measurement.Fit, measurement.Size));
    }

    // The side is finished, and the other item sets the height: 40, as in TheRowIsAsHighAsItsAutoWidthsNeed.
    [Fact]
    public void AFinishedFlexItemDoesntCountForTheHeight()
    {
        var after = new Column([new PageBreak(), LowerThenWide()], 0);
        var row = new Row([Flex(1, new FixedBlock("Side", 40, 100, Blue)), Auto(after)], 0);
        Assert.True(row.Draw(new Size(400, 100), NullCanvas.Instance, Page()));

        Assert.Equal(new Size(140, 40), row.Measure(new Size(double.PositiveInfinity, 600), Page()).Size);
    }

    // In a height of 100 the picture, turned to 32 x 48, grows to 66.7 wide, and the 33.3 that are left are too narrow for
    // the block. In an unbounded height it keeps its 32 (#285).
    [Fact]
    public void WhereContentKeepsItsHeightsTheItemsKeepTheirWidths()
    {
        var row = new Row([Auto(TurnedPicture()), Flex(1, new FixedBlock("Block", 50, 90, Blue))], 0);
        var space = new Size(100, 100);

        var ordinary = row.Measure(space, Page());
        var (own, x) = BlockOnAKeepingPage(row, space);

        Assert.Equal(Fit.None, ordinary.Fit);
        Assert.Equal((Fit.Full, new Size(100, 90)), (own.Fit, own.Size));
        Assert.Equal(32, x);
    }

    [Fact]
    public void WhereContentKeepsItsHeightsTheItemsOfARowThatFitsStillFillTheHeight()
    {
        var row = new Row([Auto(TurnedPicture()), Flex(1, new FixedBlock("Block", 50, 90, Blue))], 0);

        var (own, x) = BlockOnAKeepingPage(row, new Size(200, 100));

        Assert.Equal((Fit.Full, new Size(200, 100)), (own.Fit, own.Size));
        Assert.Equal(200 / 3.0, x, 1e-9);
    }

    // At a page's foot an auto item that fits nothing makes the Row None, rather than being measured at width 0.
    [Fact]
    public void AnAutoItemThatFitsNothingMakesTheRowNone()
    {
        var row = new Row([Auto(new NarrowThrower("Text", 50, 100)), Flex(1, Probe(10, 10))], 0);

        var measurement = row.Measure(new Size(495, 50), Page());

        Assert.Equal((Fit.None, "Row > Auto 1 > Text"), (measurement.Fit, measurement.Source.Path));
    }

    [Fact]
    public void ItIsNoneIfAnyItemIsAndPartialIfAnyItemIs()
    {
        var none = new Row([Fixed(50, Probe(10, 10)), Fixed(50, new FixedBlock("Big", 50, 800, Blue))], 0).Measure(Space, Page());
        var partial = new Row([Fixed(50, new SplittingBlock("Lines", 50, 10, 100, Blue)), Fixed(50, Probe(10, 10))], 0).Measure(Space, Page());

        Assert.Equal((Fit.None, "Row > Fixed 2 > Big"), (none.Fit, none.Source.Path));
        Assert.Equal((Fit.Partial, "Row > Fixed 1 > Lines", 740.0), (partial.Fit, partial.Source.Path, partial.Size.Height));
    }

    [Fact]
    public void FixedAndAutoWiderThanTheSpaceThrows()
    {
        var row = new Row([Fixed(300, Probe(10, 10)), Auto(Probe(250, 10))], 5);

        var error = Assert.Throws<LayoutException>(() => row.Measure(Space, Page()));

        Assert.Equal("Page 1 > Row", error.ElementPath);
        Assert.Equal("Page 1 > Row: its fixed and auto items and spacing need 555 pt, and the space is 495 pt.", error.Message);
        Assert.Equal(495, error.AvailableWidth);
    }

    [Fact]
    public void AtInfiniteWidthFlexItemsMeasureLikeAuto()
    {
        var row = new Row([Fixed(100, Probe(10, 10)), Flex(1, Probe(60, 10))], 5);

        var measurement = row.Measure(new Size(double.PositiveInfinity, 100), Page());

        Assert.Equal((Fit.Full, new Size(165, 10)), (measurement.Fit, measurement.Size));
    }

    [Fact]
    public void AnEmptyRowKeepsTheContract() => ElementContract.Check(() => new Row([], 0), new Size(100, 100), new Size(0, 0));

    [Fact]
    public void ARowOfAutoItemsKeepsTheContract() => ElementContract.Check(
        () => new Row([Auto(new SplittingBlock("Short", 60, 10, 3, Blue)), Auto(new SplittingBlock("Long", 100, 10, 100, Blue))], 5),
        new Size(495, 50.5), new Size(300.25, 742));

    // Below 68 points the fixed and auto items and the spacing can never fit, and the Row throws, so no smaller size.
    [Fact]
    public void KeepsTheContract() => ElementContract.Check(
        () => new Row(
            [Fixed(40, new SplittingBlock("A", 40, 12, 30, Blue)), Auto(Probe(20, 50)), Flex(2, new SplittingBlock("B", 10, 7, 50, Blue))],
            4),
        new Size(500, 700), new Size(100, 250), new Size(70, 5));

    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void RefusesABadFixedWidth(double width) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Row([Fixed(width, Probe(1, 1))], 0));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void RefusesABadFlexWeight(double weight) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Row([Flex(weight, Probe(1, 1))], 0));

    [Fact]
    public void RefusesNegativeSpacing() => Assert.Throws<ArgumentOutOfRangeException>(() => new Row([Auto(Probe(1, 1))], -1));

    /// <summary>The row's measurement and its block's place, in the space, on a page whose content keeps its own heights.</summary>
    private static (Measurement Measurement, double X) BlockOnAKeepingPage(Row row, Size space)
    {
        var page = Page().KeepingOwnHeights();
        var canvas = new RecordingCanvas();
        canvas.BeginPage(595, 842);
        var measurement = row.Measure(space, page);
        _ = row.Draw(space, canvas, page);
        canvas.EndPage();
        return (measurement, Assert.Single(canvas.Pages[0].Calls, call => call.Kind == "Rectangle").X);
    }

    private static QuarterTurn TurnedPicture() => new(left: true, new ImageElement(RasterImage.Read(TestImages.Bytes("rgb.jpg")), ImageFit.Contain));

    private static Column LowerThenWide() =>
        new([new LowerWhereWider("Block", 40, 30, 100, 20, Blue), new FixedBlock("Wide", 100, 10, Blue)], 0);

    private static RecordingCanvas Generate(Element content)
    {
        var canvas = new RecordingCanvas();
        LayoutEngine.Generate([new PageSet(595, 842, new Margins(50, 50, 50, 50), null, null, content, null)], canvas);
        return canvas;
    }

    private static SpaceProbe Probe(double width, double height) => new("Probe", width, height, Blue);

    private static RowItem Fixed(double width, Element element) => new(RowItemKind.Fixed, width, element);

    private static RowItem Flex(double weight, Element element) => new(RowItemKind.Flex, weight, element);

    private static RowItem Auto(Element element) => new(RowItemKind.Auto, 0, element);

    private static PageContext Page() => new(1, 1, isRenderPass: true);
}
