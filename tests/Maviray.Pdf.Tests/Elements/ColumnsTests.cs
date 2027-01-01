using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Elements;

// Columns on their own (spec FL-01; P3.21 plan, rulings 1 to 8): in a space of 500 x 120, Columns(2, 20) gives two
// columns 240 wide, at x 0 and 260, and the child fills them in turn. Measuring draws the child through the columns
// before the last onto nothing, then puts it back where it stood.
public sealed class ColumnsTests
{
    private const string NeedsABoundedWidth = "columns need a bounded width, which a Row's Auto item, an element in a line of text and an item of a wrap don't give.";

    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly Size Space = new(500, 120);

    [Fact]
    public void AShortChildStaysInTheFirstColumn()
    {
        var (measurement, calls) = ElementCanvas.Draw(new Columns(2, 20, Lines(5)), Space);

        Assert.Equal((Fit.Full, new Size(500, 50)), (measurement.Fit, measurement.Size));
        Assert.Equal([(0d, 5)], ByColumn(calls));
    }

    [Fact]
    public void TheGapAndCountSetTheColumns()
    {
        var (measurement, calls) = ElementCanvas.Draw(new Columns(3, 10, new SplittingBlock("Lines", 160, 10, 36, Blue)), Space);

        Assert.Equal((Fit.Full, new Size(500, 120)), (measurement.Fit, measurement.Size));
        Assert.Equal([(0d, 12), (170d, 12), (340d, 12)], ByColumn(calls));
    }

    [Fact]
    public void APageBreakEndsAColumnAndTheTallestSetsTheHeight()
    {
        var (measurement, calls) = ElementCanvas.Draw(new Columns(2, 20, BrokenColumn()), Space);

        Assert.Equal((Fit.Full, new Size(500, 80)), (measurement.Fit, measurement.Size));
        Assert.Equal([new CanvasCall("Rectangle", 0, 0, 240, 30, Blue), new CanvasCall("Rectangle", 260, 0, 240, 80, Blue)], calls);
    }

    // Measuring draws the lines and then throws, and the lines are there again for the next measure (#278).
    [Fact]
    public void AChildThatThrowsWhileItIsTriedIsPutBack()
    {
        var child = new Column([Lines(10), new DrawThrower("Thrower")], 0);
        var page = new PageContext(1, 1, isRenderPass: true);

        Assert.Throws<InvalidOperationException>(() => new Columns(2, 20, child).Measure(Space, page));

        Assert.Equal(101, child.Measure(Space, page).Size.Height);
    }

    [Fact]
    public void AKeepTogetherThatDoesntFitMovesToTheNextColumn()
    {
        var child = new Column([new FixedBlock("A", 240, 100, Blue), new KeepTogether(Lines(5))], 0);

        var (measurement, calls) = ElementCanvas.Draw(new Columns(2, 20, child), Space);

        Assert.Equal((Fit.Full, new Size(500, 100)), (measurement.Fit, measurement.Size));
        Assert.Equal([(0d, 1), (260d, 5)], ByColumn(calls));
    }

    // The second column starts empty, as a page does, so a KeepTogether taller than it splits there, and the columns
    // are as tall as the part it holds (#179's review).
    [Fact]
    public void AKeepTogetherTallerThanAColumnSplitsInTheNextColumn()
    {
        var child = new Column([new FixedBlock("A", 240, 100, Blue), new KeepTogether(Lines(20))], 0);

        var (measurement, calls) = ElementCanvas.Draw(new Columns(2, 20, child), Space);

        Assert.Equal((Fit.Partial, new Size(500, 120)), (measurement.Fit, measurement.Size));
        Assert.Equal([(0d, 1), (260d, 12)], ByColumn(calls));
    }

    // Measuring draws the second column onto nothing on the page that relaxes the KeepTogether, as the real draw does,
    // so the third column holds its last 8 lines, and the child ends there.
    [Fact]
    public void InThreeColumnsATallKeepTogetherEndsInTheThird()
    {
        var child = new Column([new FixedBlock("A", 160, 100, Blue), new KeepTogether(new SplittingBlock("Lines", 160, 10, 20, Blue))], 0);

        var (measurement, calls) = ElementCanvas.Draw(new Columns(3, 10, child), Space);

        Assert.Equal((Fit.Full, new Size(500, 120)), (measurement.Fit, measurement.Size));
        Assert.Equal([(0d, 1), (170d, 12), (340d, 8)], ByColumn(calls));
    }

    [Fact]
    public void NothingInTheFirstColumnIsTheChildsNone()
    {
        var measurement = new Columns(2, 20, new FixedBlock("Wide", 300, 10, Blue)).Measure(Space, Page());

        Assert.Equal((Fit.None, "Columns > Wide"), (measurement.Fit, measurement.Source.Path));
        Assert.Equal((new Size(240, 120), new Size(300, 10)), (measurement.Space, measurement.Needed));
    }

    [Fact]
    public void AColumnWithNoRoomIsNone()
    {
        var narrow = new Columns(3, 20, new Column([], 0)).Measure(new Size(30, 100), Page());
        var exact = new Columns(3, 20, new Column([], 0)).Measure(new Size(40, 100), Page());

        Assert.Equal((Fit.None, "Columns", new Size(30, 100)), (narrow.Fit, narrow.Source.Path, narrow.Space));
        Assert.Equal((Fit.Full, new Size(40, 0)), (exact.Fit, exact.Size));
    }

    [Fact]
    public void AnUnboundedWidthThrows()
    {
        var error = Assert.Throws<LayoutException>(() => new Columns(2, 20, Lines(5)).Measure(new Size(double.PositiveInfinity, 120), Page()));

        Assert.Equal("Page 1 > Columns: " + NeedsABoundedWidth, error.Message);
        Assert.Equal(NeedsABoundedWidth, Columns.NeedsABoundedWidth);
    }

    // Under AutoHeight, or in a Column item, Columns are drawn in a height other than the one they measured, and each
    // column is laid out again in it (P3.21 plan, ruling 4).
    [Fact]
    public void ItDrawsInTheSizeItIsGivenNotTheOneItMeasured()
    {
        var columns = new Columns(2, 20, Lines(30));
        var page = Page();

        Assert.Equal(Fit.Partial, columns.Measure(Space, page).Fit);
        var drawn = Draw(columns, new Size(500, 60), page);
        var after = columns.Measure(Space, page);

        Assert.Equal([(0d, 6), (260d, 6)], ByColumn(drawn));
        Assert.Equal((Fit.Full, new Size(500, 120)), (after.Fit, after.Size));
        Assert.Equal([(0d, 12), (260d, 6)], ByColumn(Draw(columns, Space, page)));
    }

    [Fact]
    public void MeasuringLeavesTheChildWhereItStood()
    {
        var columns = new Columns(2, 20, Lines(60));
        var page = Page();
        var fits = new List<Fit>();
        var drawn = new List<int>();

        for (var round = 0; round < 3; round++)
        {
            _ = columns.Measure(Space, page);
            fits.Add(columns.Measure(Space, page).Fit);
            drawn.Add(Draw(columns, Space, page).Count);
        }

        Assert.Equal([Fit.Partial, Fit.Partial, Fit.Full], fits);
        Assert.Equal([24, 24, 12], drawn);
    }

    // A measure keeps its result for the page and the size, so measuring again draws nothing more; a draw ends what was
    // kept, and the next page's measure replays the two columns drawn (P3.21 plan, rulings 3, 5 and 7).
    [Fact]
    public void MeasuringAgainAtTheSamePageAndSizeDrawsNothing()
    {
        var counter = new CallCounter(Lines(60));
        var columns = new Columns(2, 20, counter);
        var first = Page();
        var draws = new List<int>();

        _ = columns.Measure(Space, first);
        draws.Add(counter.Draws);
        _ = columns.Measure(Space, first);
        draws.Add(counter.Draws);
        _ = columns.Measure(new Size(500, 60), first);
        draws.Add(counter.Draws);
        _ = columns.Draw(Space, NullCanvas.Instance, first);
        draws.Add(counter.Draws);
        _ = columns.Measure(Space, new PageContext(2, 2, isRenderPass: true));
        draws.Add(counter.Draws);

        Assert.Equal([1, 1, 2, 4, 7], draws);
    }

    [Fact]
    public void KeepsTheContract()
    {
        Size[] sizes = [Space, new(500, 35), new(500, 5), new(30, 100)];

        ElementContract.CheckBounded(() => new Columns(2, 20, Lines(30)), sizes);
        ElementContract.CheckBounded(() => new Columns(2, 20, BrokenColumn()), sizes);
    }

    [Fact]
    public void ShowsPageCountAsItsChild()
    {
        Assert.True(new Columns(2, 20, new PageCountBlock("Count", _ => 10)).ShowsPageCount);
        Assert.False(new Columns(2, 20, Lines(5)).ShowsPageCount);
    }

    [Theory]
    [InlineData(0, 0, "count")]
    [InlineData(-1, 0, "count")]
    [InlineData(2, -1, "gap")]
    [InlineData(2, double.NaN, "gap")]
    [InlineData(2, double.PositiveInfinity, "gap")]
    public void TheArgumentsAreChecked(int count, double gap, string paramName) =>
        Assert.Equal(paramName, Assert.Throws<ArgumentOutOfRangeException>(() => new Columns(count, gap, Lines(5))).ParamName);

    [Fact]
    public void TheChildIsItsOnlyChild()
    {
        var child = Lines(5);
        var columns = new Columns(2, 20, child);

        Assert.Same(child, columns.OnlyChild);
        Assert.Same(columns, child.Parent);
    }

    private static SplittingBlock Lines(int count) => new("Lines", 240, 10, count, Blue);

    private static Column BrokenColumn() =>
        new([new FixedBlock("A", 240, 30, Blue), new PageBreak(), new FixedBlock("B", 240, 80, Blue)], 0);

    private static PageContext Page() => new(1, 1, isRenderPass: true);

    private static List<CanvasCall> Draw(Element element, Size size, PageContext page)
    {
        var canvas = new RecordingCanvas();
        canvas.BeginPage(595, 842);
        _ = element.Draw(size, canvas, page);
        canvas.EndPage();
        return canvas.Pages[0].Calls;
    }

    private static List<(double X, int Count)> ByColumn(List<CanvasCall> calls) =>
        [.. calls.GroupBy(call => call.X).Select(group => (group.Key, group.Count()))];
}
