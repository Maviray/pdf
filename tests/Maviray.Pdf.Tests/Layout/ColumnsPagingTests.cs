using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Layout;

// Columns in the engine (spec FL-01; P3.21 plan, rulings 3 to 9), on pages 520 x 140 with margins of 10: the space is
// 500 x 120, and Columns(2, 20) gives two columns 240 wide, at x 10 and 270. The child flows on from page to page, and
// only the real draw records: the trial draws and the replays that measuring takes see a quiet page.
public sealed class ColumnsPagingTests
{
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly RgbColor Red = new(1, 0, 0);
    private static readonly RgbColor Green = new(0, 0.5, 0);
    private static readonly RgbColor Grey = new(0.9, 0.9, 0.9);

    [Fact]
    public void TheChildFillsEachColumnInTurn()
    {
        var canvas = Generate(new Columns(2, 20, Lines(30)));

        Assert.Equal(2, canvas.Pages.Count);
        Assert.Equal(Places(10, 12, 12), Drawn(canvas.Pages[0], Blue));
        Assert.Equal(Places(10, 6), Drawn(canvas.Pages[1], Blue));
    }

    // The KeepTogether doesn't fit below A, and the empty second column can't hold it either, so it splits there, as at
    // the top of a page (#179's review). Page 2's measure draws its first column, then puts the child back by replaying
    // page 1's columns, the second on a page that relaxes the KeepTogether, so it splits there again.
    [Fact]
    public void AKeepTogetherTallerThanAColumnSplitsAtTheTopOfTheNextColumn()
    {
        var child = new Column([new FixedBlock("A", 240, 100, Blue), new KeepTogether(new SplittingBlock("Red", 240, 10, 30, Red))], 0);

        var canvas = Generate(new Columns(2, 20, child));

        Assert.Equal(2, canvas.Pages.Count);
        Assert.Equal([(10d, 10d)], Drawn(canvas.Pages[0], Blue));
        Assert.Equal(Places(10, [270], 12), Drawn(canvas.Pages[0], Red));
        Assert.Equal(Places(10, 12, 6), Drawn(canvas.Pages[1], Red));
    }

    // At the top of the second column only the outer KeepTogether is relaxed: Red's 6 lines fit there, and Green's 10
    // fit the next column whole, so they move there, as on a page (TB-12).
    [Fact]
    public void AtTheTopOfAColumnKeepTogethersAreRelaxedOneAtATime()
    {
        var group = new KeepTogether(new Column(
            [new KeepTogether(new SplittingBlock("Red", 240, 10, 6, Red)), new KeepTogether(new SplittingBlock("Green", 240, 10, 10, Green))],
            0));

        var canvas = Generate(new Columns(2, 20, new Column([new FixedBlock("A", 240, 100, Blue), group], 0)));

        Assert.Equal(2, canvas.Pages.Count);
        Assert.Equal(Places(10, [270], 6), Drawn(canvas.Pages[0], Red));
        Assert.Empty(Drawn(canvas.Pages[0], Green));
        Assert.Equal(Places(10, 10), Drawn(canvas.Pages[1], Green));
    }

    // The SourceHider names itself as the source of the KeepTogether's None, so at the top of the second column every
    // element is relaxed, as on a page (TB-12).
    [Fact]
    public void WhenTheSourceCantBeRelaxedEveryElementInTheColumnIs()
    {
        var child = new Column([new FixedBlock("A", 240, 100, Blue), new SourceHider(new KeepTogether(new SplittingBlock("Red", 240, 10, 20, Red)))], 0);

        var canvas = Generate(new Columns(2, 20, child));

        Assert.Equal(2, canvas.Pages.Count);
        Assert.Equal(Places(10, [270], 12), Drawn(canvas.Pages[0], Red));
        Assert.Equal(Places(10, 8), Drawn(canvas.Pages[1], Red));
    }

    // Nothing in the first column is the child's own None, so the error names what can't fit and the column it had.
    [Fact]
    public void AnElementWiderThanAColumnIsNamed()
    {
        var error = Assert.Throws<LayoutException>(() => Generate(new Columns(2, 20, new FixedBlock("Wide", 300, 10, Blue))));

        Assert.Equal("Page 1 > Content > Columns > Wide: it can never fit. The space is 240 \u00D7 120 pt, and it needs 300 \u00D7 10 pt.", error.Message);
    }

    [Fact]
    public void OneColumnIsTheChildAlone()
    {
        var alone = Generate(Lines(30));
        var columns = Generate(new Columns(1, 20, Lines(30)));

        Assert.Equal(3, alone.Pages.Count);
        Assert.Equal(alone.Pages.Count, columns.Pages.Count);
        for (var i = 0; i < alone.Pages.Count; i++)
        {
            Assert.Equal(alone.Pages[i].Calls, columns.Pages[i].Calls);
        }
    }

    // A Column draws an item in the size it measured, 500 x 70 under the top block (P3.21 plan, ruling 4).
    [Fact]
    public void InAColumnItIsDrawnAtItsMeasuredSize()
    {
        var content = new Column([new FixedBlock("Top", 500, 50, Grey), new Columns(2, 20, Lines(30))], 0);

        var canvas = Generate(content);

        Assert.Equal(2, canvas.Pages.Count);
        Assert.Equal(Places(60, 7, 7), Drawn(canvas.Pages[0], Blue));
        Assert.Equal(Places(10, 12, 4), Drawn(canvas.Pages[1], Blue));
    }

    [Fact]
    public void UnderAutoHeightAPageIsAsTallAsItsTallestColumn()
    {
        var canvas = Generate(new Columns(2, 20, Lines(30)), autoHeight: true);

        Assert.Equal([140d, 80d], canvas.Pages.Select(page => page.Height));
        Assert.Equal(Places(10, 12, 12), Drawn(canvas.Pages[0], Blue));
        Assert.Equal(Places(10, 6), Drawn(canvas.Pages[1], Blue));
    }

    // The engine draws AutoHeight content in the height it measured, 50, and the probe fills the column it is drawn in:
    // 240 x 50, not the 120 the maximum leaves (P3.21 plan, rulings 4 and 9).
    [Fact]
    public void UnderAutoHeightAShortChildStaysInTheFirstColumn()
    {
        var canvas = Generate(new Columns(2, 20, new SpaceProbe("Probe", 100, 50, Blue)), autoHeight: true);

        var page = Assert.Single(canvas.Pages);
        Assert.Equal((520d, 70d), (page.Width, page.Height));
        Assert.Equal(new CanvasCall("Rectangle", 10, 10, 240, 50, Blue), Assert.Single(page.Calls));
    }

    // Two blocks of 40 fit a column 110 high, so a page holds four; a trial draw or a replay that recorded its tallies
    // would count them again.
    [Fact]
    public void OnlyTheRealDrawRecords()
    {
        var blocks = new Column(Enumerable.Range(1, 10).Select(i => new TallyBlock($"Block {i}", 40, "n", 1)), 0);
        var probe = new TallyProbe("Probe", "n", _ => 10);

        _ = Generate(new Columns(2, 20, blocks), footer: probe, usesPageInfo: true);

        Assert.Equal([(1, 4m, 0m, true), (2, 4m, 4m, true), (3, 2m, 8m, true)], probe.Shown.Where(shown => shown.Render));
    }

    [Fact]
    public void ReplaysCarryNoSink()
    {
        var probe = new SinkProbe("Probe");

        _ = Generate(new Columns(2, 20, new Column([probe, Lines(40)], 0)), sink: new DiagnosticSink(null));

        Assert.True(probe.Draws.Count(draw => draw.Render) > 1);
        Assert.Single(probe.Draws, draw => draw.HasSink);
    }

    // The probe is drawn on page 1; page 2's measure replays page 1's columns, and tells the probe page 1 again.
    [Fact]
    public void AReplayTellsEachPartThePageItWasDrawnOn()
    {
        var probe = new PageProbe("Probe", _ => 0);

        var canvas = Generate(new Columns(2, 20, new Column([probe, Lines(40)], 0)));

        Assert.Equal(2, canvas.Pages.Count);
        Assert.True(probe.Shown.Count > 1);
        Assert.All(probe.Shown, shown => Assert.Equal(1, shown.Number));
    }

    [Fact]
    public void NestedColumnsLoseNothing()
    {
        var inner = new Columns(2, 10, new SplittingBlock("Lines", 115, 10, 100, Blue));

        var canvas = Generate(new Columns(2, 20, inner));

        Assert.Equal([48, 48, 4], canvas.Pages.Select(page => page.Calls.Count));
        Assert.Equal(Places(10, [10, 135, 270, 395], 12, 12, 12, 12), Drawn(canvas.Pages[0], Blue));
        Assert.Equal(Places(10, [10, 135, 270, 395], 12, 12, 12, 12), Drawn(canvas.Pages[1], Blue));
        Assert.Equal(Places(10, 4), Drawn(canvas.Pages[2], Blue));
    }

    // The inner columns stand at x 10, 135, 270 and 395. The KeepTogether splits at the top of the inner second column,
    // and runs on through the outer second column, so page 1 holds 36 of its 50 lines (#179's review).
    [Fact]
    public void NestedColumnsFillThePageAroundATallKeepTogether()
    {
        var inner = new Columns(2, 10, new Column([new FixedBlock("A", 115, 100, Blue), new KeepTogether(new SplittingBlock("Red", 115, 10, 50, Red))], 0));

        var canvas = Generate(new Columns(2, 20, inner));

        Assert.Equal(2, canvas.Pages.Count);
        Assert.Equal(Places(10, [135, 270, 395], 12, 12, 12), Drawn(canvas.Pages[0], Red));
        Assert.Equal(Places(10, [10, 135], 12, 2), Drawn(canvas.Pages[1], Red));
    }

    // Turned left, the columns get the 120 across as their height's width: two columns 50 wide and 500 high, at x 10 and
    // 80 before the turn, so the 60 lines fit in full, 50 and 10.
    [Fact]
    public void TurnedLeftTheColumnsShareTheHeight()
    {
        var canvas = Generate(new QuarterTurn(left: true, new Columns(2, 20, new SplittingBlock("Lines", 50, 10, 60, Blue))));

        var page = Assert.Single(canvas.Pages);
        Assert.Equal("Transform", page.Calls[0].Kind);
        Assert.Equal(Places(10, [10, 80], 50, 10), Drawn(page, Blue));
    }

    // At 1, the columns hold 24 of the 48 lines; at half size they are laid out in 1000 x 240, and hold 24 each. The scale
    // is a multiple of 1/1024, and at 513/1024 they hold 23 each, so it is half, and the second column stands at x 520
    // before the scale. Each scale tried measures the columns in a size of its own.
    [Fact]
    public void ShrunkToFitTheColumnsAreMeasuredAtEachScale()
    {
        var canvas = Generate(new ShrinkToFit(new Columns(2, 20, Lines(48))));

        var page = Assert.Single(canvas.Pages);
        Assert.Equal(Transform.Scaling(0.5, 0.5), page.Calls[0].Transform);
        Assert.Equal(Places(10, [10, 520], 24, 24), Drawn(page, Blue));
    }

    [Fact]
    public void ColumnsInAFooterRepeatOnEveryPage()
    {
        var footer = new Columns(2, 20, new Column([new FixedBlock("Left", 240, 10, Red), new PageBreak(), new FixedBlock("Right", 240, 10, Red)], 0));

        var canvas = Generate(Lines(30), footer: footer);

        Assert.Equal([11, 11, 8], canvas.Pages.Select(page => Drawn(page, Blue).Count));
        Assert.All(canvas.Pages, page => Assert.Equal([(10d, 120d), (270d, 120d)], Drawn(page, Red)));
    }

    private static SplittingBlock Lines(int count) => new("Lines", 240, 10, count, Blue);

    private static RecordingCanvas Generate(Element content, Element? footer = null, bool autoHeight = false, bool usesPageInfo = false, DiagnosticSink? sink = null)
    {
        var canvas = new RecordingCanvas();
        LayoutEngine.Generate([new PageSet(520, 140, new Margins(10, 10, 10, 10), null, null, content, footer, usesPageInfo, autoHeight: autoHeight)], canvas, sink);
        return canvas;
    }

    private static List<(double X, double Y)> Drawn(RecordedPage page, RgbColor color) =>
        [.. page.Calls.Where(call => call.Color == color).Select(call => (call.X, call.Y))];

    // Lines 10 high from the top, down each column in turn; the columns stand at x 10 and 270.
    private static List<(double X, double Y)> Places(double top, params int[] counts) => Places(top, [10, 270], counts);

    private static List<(double X, double Y)> Places(double top, double[] lefts, params int[] counts) =>
        [.. counts.SelectMany((count, column) => Enumerable.Range(0, count).Select(k => (lefts[column], top + (10d * k))))];
}
