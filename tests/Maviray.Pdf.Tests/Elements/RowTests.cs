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

        LayoutEngine.Generate([new(595, 842, new(50, 50, 50, 50), null, null, row, null)], canvas);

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

        LayoutEngine.Generate([new(595, 842, new(50, 50, 50, 50), null, null, row, null)], canvas);

        Assert.All(canvas.Pages[1].Calls, call => Assert.Equal(110, call.X));
    }

    // At an infinite width, a Row of flex items reports the width at which each item gets its own width at least.
    [Fact]
    public void AnAutoRowOfFlexItemsFitsAtTheWidthItReports()
    {
        var inner = new Row([Flex(1, new FixedBlock("Wide", 100, 10, Blue)), Flex(1, new FixedBlock("Narrow", 20, 10, Blue))], 0);
        var row = new Row([Auto(inner), Flex(1, Probe(10, 10))], 0);

        var atInfinity = inner.Measure(new(double.PositiveInfinity, 100), Page());
        var canvas = new RecordingCanvas();
        LayoutEngine.Generate([new(595, 842, new(50, 50, 50, 50), null, null, row, null)], canvas);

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

        LayoutEngine.Generate([new(595, 842, new(50, 50, 50, 50), null, null, row, null)], canvas);

        Assert.Equal(2, canvas.Pages.Count);
    }

    // Drawn at its measured width, as an Align draws it, a Row of auto items keeps its places when one finishes.
    [Fact]
    public void AFinishedAutoItemKeepsItsWidthUnderAnAlign()
    {
        var row = new Row([Auto(new SplittingBlock("Short", 60, 10, 3, Blue)), Auto(new SplittingBlock("Long", 100, 10, 100, Blue))], 5);
        var canvas = new RecordingCanvas();

        LayoutEngine.Generate(
            [new(595, 842, new(50, 50, 50, 50), null, null, new Align(HorizontalAlignment.Left, null, row), null)],
            canvas);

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

        var measurement = new Row([Auto(column), Flex(1, new FixedBlock("Flex", 10, 5, Blue))], 0).Measure(new(300, 700), Page());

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
            var measurement = row.Measure(new(width, height), Page());
            for (var lower = height; lower >= measurement.Size.Height; lower--)
            {
                var again = row.Measure(new(width, lower), Page());
                Assert.Equal((height, lower, measurement.Fit, measurement.Size), (height, lower, again.Fit, again.Size));
            }
        }
    }

    // In the 20 that it needs, it fits nothing at an infinite width, and nothing is as wide as it is.
    [Fact]
    public void AnAutoItemWithoutWidthKeepsTheHeightItFitsIn()
    {
        var row = new Row([Auto(new LowerWhereWider("Line", 0, 30, 0, 20, Blue))], 0);

        Assert.Equal(new(0, 30), row.Measure(new(300, 700), Page()).Size);
    }

    // In the 10 that its block needs, the picture's place has no height and so no width, and the row in it throws.
    [Fact]
    public void AnAutoItemThatThrowsInTheLowerHeightKeepsTheHigherOne()
    {
        var picture = new AspectRatio(1, new Row([new(RowItemKind.Fixed, 20, new FixedBlock("Picture", 20, 10, Blue))], 0));
        var row = new Row([Auto(new Column([new FixedBlock("Wide", 100, 10, Blue), picture], 0))], 0);

        var measurement = row.Measure(new(300, 60), Page());

        Assert.Equal((Fit.Partial, new Size(100, 60)), (measurement.Fit, measurement.Size));
    }

    // In the 280, the item is 25 wide, as its box doesn't fit at an infinite width. In all that is less, the box alone does,
    // and it is wider. A column draws the row in the 110 that it took, and an alignment in the 25 too (#289).
    [Theory]
    [InlineData(400)]
    [InlineData(double.PositiveInfinity)]
    public void ARowThatFitsInFullDoesSoInEveryLowerHeight(double width)
    {
        var row = new Row([Auto(WiderWhereLower())], 0);
        var page = Page();
        for (var height = 280; height >= 110; height--)
        {
            var measurement = row.Measure(new(width, height), page);
            var atItsWidth = row.Measure(new(25, height), page);

            Assert.Equal((height, Fit.Full, new Size(25, 110)), (height, measurement.Fit, measurement.Size));
            Assert.Equal((height, Fit.Full, new Size(25, 110)), (height, atItsWidth.Fit, atItsWidth.Size));
        }
    }

    [Fact]
    public void ARowIsDrawnWithTheWidthsThatItFitsWith()
    {
        var canvas = Generate(new Column([new Row([Auto(WiderWhereLower())], 0), new FixedBlock("Next", 20, 20, Blue)], 0));

        Assert.Equal(
            [(50.0, 25.0, 40.0), (90, 25, 12.5), (140, 25, 20), (160, 20, 20)],
            Assert.Single(canvas.Pages).Calls.Select(call => (call.Y, call.Width, call.Height)));
    }

    // Here the row is asked in the 160 that the inner column takes. All of the item fits there too where its box is wider,
    // but in 150, and then nothing is left for the block. With a flex item, the row is as wide as the page in any case.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ARowIsNoHigherThanItSaid(bool flex)
    {
        var item = new Column([new FixedBlock("First", 25, 40, Blue), BoxInABox()], 0);
        var row = new Row(flex ? [Auto(item), Flex(1, new Column([], 0))] : [Auto(item)], 0);
        var inner = new Column([row, new FixedBlock("Below", 20, 60, Blue)], 0);

        var canvas = Generate(new Column([inner, new FixedBlock("Next", 20, 20, Blue)], 0));

        Assert.Equal([50.0, 90, 140, 200], Assert.Single(canvas.Pages).Calls.Select(call => call.Y));
    }

    // At an infinite width, the flex item had its own 10. In the 100 it gets the 75 that the auto item leaves.
    [Fact]
    public void AFlexItemTakesWhatTheKeptWidthsLeave()
    {
        var row = new Row([Auto(WiderWhereLower()), Flex(1, Probe(10, 10))], 0);
        var page = Page();
        Assert.Equal(new(35, 110), row.Measure(new(double.PositiveInfinity, 280), page).Size);
        var canvas = new RecordingCanvas();
        canvas.BeginPage(595, 842);

        Assert.True(row.Draw(new(100, 110), canvas, page));

        canvas.EndPage();
        Assert.Equal([(0.0, 25.0), (0, 25), (0, 25), (25, 75)], canvas.Pages[0].Calls.Select(call => (call.X, call.Width)));
    }

    // In 60 the last block would be the widest at an infinite width, and as wide as that, all would be 45 high, as it was.
    // But in 45 it would have no room at an infinite width, so the row would be 55 high for it (#280). With a flex item, the
    // row is as wide as the space in any case.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ARowWithOtherWidthsThatNeedMoreHeightKeepsItsOwn(bool flex)
    {
        var item = new Column(
            [
                new FixedBlock("First", 60, 5, Blue),
                new PickyAtInfiniteWidth("Picky", 1, 10, 100, Blue),
                new LowerWhereWider("Lower", 40, 30, 60, 20, Blue),
                new PickyAtInfiniteWidth("Widest", 70, 10, double.PositiveInfinity, Blue),
            ],
            0);
        var row = new Row(flex ? [Auto(item), Flex(1, new Column([], 0))] : [Auto(item)], 0);
        var page = Page();

        Assert.Equal(new(flex ? 300 : 60, 45), row.Measure(new(300, 300), page).Size);
        Assert.Equal(new(flex ? 300 : 60, 45), row.Measure(new(300, 60), page).Size);
        Assert.Equal(new(flex ? 300 : 70, 55), row.Measure(new(300, 60), Page()).Size);
    }

    // What the row said counts until it is drawn or reset, and on that page only.
    [Fact]
    public void ARowForgetsWhatItSaidOnceItIsDrawnOrResetOrOnAnotherPage()
    {
        var row = new Row([Auto(WiderWhereLower())], 0);
        var (whole, lower) = (new Size(400, 280), new Size(400, 110));
        var page = Page();
        Assert.Equal(Fit.Full, row.Measure(whole, page).Fit);

        Assert.Equal(Fit.Partial, row.Measure(lower, Page()).Fit);
        Assert.Equal(Fit.Full, row.Measure(whole, Page()).Fit);
        Assert.Equal(Fit.Full, row.Measure(lower, page).Fit);
        row.Reset();
        Assert.Equal(Fit.Partial, row.Measure(lower, page).Fit);

        // Only the first block fits in 40. What is left doesn't fit at an infinite width.
        Assert.Equal(Fit.Full, row.Measure(whole, page).Fit);
        Assert.True(row.Draw(new(400, 40), NullCanvas.Instance, page));
        Assert.Equal(Fit.None, row.Measure(whole, page).Fit);
    }

    // A space that is narrower than the row was, or wider or higher than the one that it was asked in, is another question.
    [Fact]
    public void ARowSaysNothingAboutOtherSpaces()
    {
        var row = new Row([Auto(WiderWhereLower()), Flex(1, Probe(10, 10))], 0);
        var page = Page();
        Assert.Equal(Fit.Full, row.Measure(new(100, 280), page).Fit);
        Assert.Equal(Fit.Partial, row.Measure(new(200, 110), page).Fit);

        row = new([Auto(WiderWhereLower())], 0);
        Assert.Equal(Fit.Full, row.Measure(new(100, 280), page).Fit);
        Assert.Throws<LayoutException>(() => row.Measure(new(20, 200), page));

        row = new([Auto(new PickyAtInfiniteWidth("Picky", 40, 10, 100, Blue))], 0);
        Assert.Equal(Fit.Full, row.Measure(new(200, 100), page).Fit);
        Assert.Equal(Fit.None, row.Measure(new(200, 101), page).Fit);
    }

    // Here a block of 200 goes on to the next page. An alignment draws the row in the 25 and the 110 that it took, and the box
    // is 35 wide there. Where nothing throws, a row that fits in part has its own widths, as the rest isn't lost.
    [Fact]
    public void ARowThatFitsInPartDoesntThrowInTheSpaceThatItTook()
    {
        var canvas = Generate(new Align(HorizontalAlignment.Center, null, new Row([Auto(GoesOn())], 0)), 380);

        Assert.Equal(2, canvas.Pages.Count);
        Assert.Equal([(50.0, 40.0), (90, 12.5), (140, 20)], canvas.Pages[0].Calls.Select(call => (call.Y, call.Height)));
        Assert.Equal([(50.0, 200.0)], canvas.Pages[1].Calls.Select(call => (call.Y, call.Height)));

        var row = new Row([Auto(GoesOn())], 0);
        var page = Page();
        Assert.Equal(new(25, 110), row.Measure(new(400, 280), page).Size);
        Assert.Equal(new(35, 110), row.Measure(new(400, 110), page).Size);
    }

    // In the 110, only a part fits at first. Once the row has said that all of it fits there, that counts.
    [Fact]
    public void ThatARowFitsInFullCountsBeforeThatAPartDoes()
    {
        var row = new Row([Auto(WiderWhereLower())], 0);
        var page = Page();

        Assert.Equal(Fit.Partial, row.Measure(new(400, 110), page).Fit);
        Assert.Equal(Fit.Full, row.Measure(new(400, 280), page).Fit);
        Assert.Equal(Fit.Full, row.Measure(new(400, 110), page).Fit);
    }

    // In 280 the item is 35 wide, and there its last block doesn't fit. In 200 it is 60 wide, and all of it does. In the 75
    // that this takes, it would be 90 wide, and the space is 85. It counts whichever the row said first.
    [Theory]
    [InlineData(280, 200)]
    [InlineData(200, 280)]
    public void ThatARowFitsInFullIsKeptWhereAPartFittedInMore(int first, int second)
    {
        var item = new Column(
            [
                new FixedBlock("First", 35, 40, Blue),
                new PickyAtInfiniteWidth("Wider", 60, 10, 170, Blue),
                new PickyAtInfiniteWidth("Widest", 90, 5, 50, Blue),
                new LowerWhereWider("Last", 30, 250, 60, 20, Blue),
            ],
            0);
        var row = new Row([Auto(item)], 0);
        var page = Page();

        foreach (var height in new[] { first, second, 75 })
        {
            var measurement = row.Measure(new(85, height), page);

            var (fit, width, taken) = height == 280 ? (Fit.Partial, 35, 55) : (Fit.Full, 60, 75);
            Assert.Equal((height, fit, new Size(width, taken)), (height, measurement.Fit, measurement.Size));
        }
    }

    // In 120 the box is 40 wide, and in 300 as wide as the block above it. The row is 120 high in both, as the side is.
    [Fact]
    public void ARowIsNoWiderThanItSaid()
    {
        var item = new Column([new FixedBlock("First", 25, 40, Blue), BoxInABox()], 0);
        var row = new Row([Auto(item), Fixed(10, new FixedBlock("Side", 10, 120, Blue))], 0);
        var page = Page();

        Assert.Equal(new(50, 120), row.Measure(new(400, 120), page).Size);
        Assert.Equal(new(35, 120), row.Measure(new(400, 300), page).Size);
        Assert.Equal(new(35, 120), row.Measure(new(400, 120), page).Size);
    }

    // In 150 the item is 60 wide, and its last block 20 high. In 300 it is as wide as its first block, and the last one 30 high.
    // In 100 both would do, and the row keeps to the lower one.
    [Fact]
    public void ARowKeepsToTheLowestThatItSaid()
    {
        var item = new Column(
            [
                new FixedBlock("First", 35, 40, Blue),
                new PickyAtInfiniteWidth("Wider", 60, 10, 170, Blue),
                new LowerWhereWider("Last", 30, 30, 60, 20, Blue),
            ],
            0);
        var row = new Row([Auto(item)], 0);
        var page = Page();

        Assert.Equal(new(60, 70), row.Measure(new(85, 150), page).Size);
        Assert.Equal(new(35, 80), row.Measure(new(85, 300), page).Size);
        Assert.Equal(new(60, 70), row.Measure(new(85, 100), page).Size);
    }

    // At an infinite width, a flex item is as wide as it is there, as an auto item is.
    [Fact]
    public void AFlexItemKeepsItsWidthAtAnInfiniteWidth()
    {
        var row = new Row([Flex(1, WiderWhereLower())], 0);
        var page = Page();
        foreach (var height in new[] { 280, 110 })
        {
            var measurement = row.Measure(new(double.PositiveInfinity, height), page);

            Assert.Equal((Fit.Full, new Size(25, 110)), (measurement.Fit, measurement.Size));
        }
    }

    // The block needs a point more than it takes, so in the height that the row took it doesn't fit, whatever the widths.
    [Fact]
    public void WhereTheKeptWidthsDontFitEitherTheRowAnswersAsItDoesWithoutThem()
    {
        var item = new Column(
            [
                new FixedBlock("First", 25, 40, Blue),
                BoxInABox(),
                new PickyBlock("Picky", 25, 20),
            ],
            0);
        var row = new Row([Auto(item)], 0);
        var page = Page();
        Assert.Equal(new(25, 110), row.Measure(new(400, 280), page).Size);

        var measurement = row.Measure(new(400, 110), page);

        Assert.Equal((Fit.Partial, new Size(35, 110)), (measurement.Fit, measurement.Size));
        var error = Assert.Throws<LayoutException>(() => row.Measure(new(25, 110), page));
        Assert.Contains("need 35 pt, and the space is 25 pt", error.Message, StringComparison.Ordinal);
    }

    // The side is higher than page 2 has room for. It still counts for the width, so what is beside it stays where it was.
    [Fact]
    public void AFinishedFlexItemNeedntFitAtInfiniteWidth()
    {
        var row = new Row([Flex(1, new SplittingBlock("Lines", 40, 10, 75, Blue)), Flex(1, new FixedBlock("Side", 60, 700, Blue))], 0);
        Assert.True(row.Draw(new(120, 742), NullCanvas.Instance, Page()));

        var measurement = row.Measure(new(double.PositiveInfinity, 600), Page());

        Assert.Equal((Fit.Full, new Size(120, 10)), (measurement.Fit, measurement.Size));
        row.Reset();
        Assert.Equal(Fit.None, row.Measure(new(double.PositiveInfinity, 600), Page()).Fit);
    }

    // The side was drawn 200 wide and 60 high. At an infinite width it would be 100 high, more than where it was drawn, so it
    // counts for no width. The lines still go on.
    [Fact]
    public void AFinishedFlexItemThatDoesntFitWhereItWasDrawnStopsNothing()
    {
        var side = new LowerWhereWider("Side", 60, 100, 200, 60, Blue);
        var row = new Row([Flex(1, new SplittingBlock("Lines", 40, 10, 7, Blue)), Flex(1, side)], 0);
        Assert.True(row.Draw(new(400, 60), NullCanvas.Instance, Page()));

        var measurement = row.Measure(new(double.PositiveInfinity, 600), Page());

        Assert.Equal((Fit.Full, new Size(80, 10)), (measurement.Fit, measurement.Size));
    }

    // The side is finished, and the other item sets the height: 40, as in TheRowIsAsHighAsItsAutoWidthsNeed.
    [Fact]
    public void AFinishedFlexItemDoesntCountForTheHeight()
    {
        var after = new Column([new PageBreak(), LowerThenWide()], 0);
        var row = new Row([Flex(1, new FixedBlock("Side", 40, 100, Blue)), Auto(after)], 0);
        Assert.True(row.Draw(new(400, 100), NullCanvas.Instance, Page()));

        Assert.Equal(new(140, 40), row.Measure(new(double.PositiveInfinity, 600), Page()).Size);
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

        var (own, x) = BlockOnAKeepingPage(row, new(200, 100));

        Assert.Equal((Fit.Full, new Size(200, 100)), (own.Fit, own.Size));
        Assert.Equal(200 / 3.0, x, 1e-9);
    }

    // At a page's foot an auto item that fits nothing makes the Row None, rather than being measured at width 0.
    [Fact]
    public void AnAutoItemThatFitsNothingMakesTheRowNone()
    {
        var row = new Row([Auto(new NarrowThrower("Text", 50, 100)), Flex(1, Probe(10, 10))], 0);

        var measurement = row.Measure(new(495, 50), Page());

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

        var measurement = row.Measure(new(double.PositiveInfinity, 100), Page());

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
    public void ARowWithAnItemThatIsWiderInALowerHeightKeepsTheContract() =>
        ElementContract.Check(() => new Row([Auto(WiderWhereLower()), Auto(Probe(5, 5))], 5), new Size(400, 280), new Size(400, 110));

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

    // In a height h, the box is h / 2 wide at an infinite width, and its content h / 4 high. That fits in its 30 up to an h
    // of 120. Where the item is 25 wide, as its blocks are, the box is 50 high, and fits.
    private static Column WiderWhereLower() => new(
        [new FixedBlock("First", 25, 40, Blue), BoxInABox(), new FixedBlock("Last", 25, 20, Blue)],
        0);

    private static Column GoesOn() => new([WiderWhereLower(), new FixedBlock("More", 25, 200, Blue)], 0);

    private static AspectRatio BoxInABox() => new(0.5, SizeLimit.MaxHeight(30, new AspectRatio(2, Probe(1, 1))));

    private static Column LowerThenWide() =>
        new([new LowerWhereWider("Block", 40, 30, 100, 20, Blue), new FixedBlock("Wide", 100, 10, Blue)], 0);

    private static RecordingCanvas Generate(Element content, double height = 842)
    {
        var canvas = new RecordingCanvas();
        LayoutEngine.Generate([new(595, height, new(50, 50, 50, 50), null, null, content, null)], canvas);
        return canvas;
    }

    private static SpaceProbe Probe(double width, double height) => new("Probe", width, height, Blue);

    private static RowItem Fixed(double width, Element element) => new(RowItemKind.Fixed, width, element);

    private static RowItem Flex(double weight, Element element) => new(RowItemKind.Flex, weight, element);

    private static RowItem Auto(Element element) => new(RowItemKind.Auto, 0, element);

    private static PageContext Page() => new(1, 1, isRenderPass: true);
}
