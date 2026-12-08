using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Layout;

// The paging loop and the passes of L-04, on the recording canvas. Pages are 595 × 842 with margins of 50, so the
// inner size is 495 × 742. With a header and a footer of 10, the content has 722.
public sealed class LayoutEngineTests
{
    private const double Width = 595;
    private const double Height = 842;

    private static readonly Margins Margins = new(50, 50, 50, 50);
    private static readonly RgbColor Black = new(0, 0, 0);
    private static readonly RgbColor Grey = new(0.9, 0.9, 0.9);
    private static readonly RgbColor Blue = new(0, 0, 1);

    [Fact]
    public void ATreeOfFixedBlocksPagesCorrectly()
    {
        var canvas = new RecordingCanvas();

        var count = LayoutEngine.Generate([Set(Blocks(30))], canvas);

        Assert.Equal(5, count);
        Assert.Equal(5, canvas.Pages.Count);
        for (var page = 0; page < 5; page++)
        {
            var blocks = canvas.Pages[page].Calls.Where(call => call.Color == Blue).Select(call => (call.X, call.Y)).ToList();
            var expected = Enumerable.Range(0, page < 4 ? 7 : 2).Select(k => (50.0, 60.0 + (100.0 * k))).ToList();
            Assert.Equal(expected, blocks);
        }
    }

    [Fact]
    public void TheHeaderAndFooterAreOnEveryPage()
    {
        var canvas = new RecordingCanvas();
        var header = new SplittingBlock("Head", 495, 5, 2, Black);

        LayoutEngine.Generate([Set(Blocks(30), header, new FixedBlock("Foot", 495, 10, Grey))], canvas);

        Assert.All(canvas.Pages, page =>
        {
            Assert.Equal([(50.0, 50.0), (50.0, 55.0)], page.Calls.Where(call => call.Color == Black).Select(call => (call.X, call.Y)));
            Assert.Equal([(50.0, 782.0)], page.Calls.Where(call => call.Color == Grey).Select(call => (call.X, call.Y)));
        });
    }

    [Fact]
    public void TheBackgroundIsFilledFirst()
    {
        var canvas = new RecordingCanvas();
        var background = new RgbColor(1, 1, 0.8);

        LayoutEngine.Generate([Set(Blocks(10), background: background)], canvas);

        Assert.Equal(2, canvas.Pages.Count);
        Assert.All(canvas.Pages, page => Assert.Equal(new CanvasCall("Rectangle", 0, 0, Width, Height, background), page.Calls[0]));
    }

    [Fact]
    public void ASecondPageSetStartsANewPage()
    {
        var canvas = new RecordingCanvas();
        var landscape = new PageSet(Height, Width, Margins, null, null, Blocks(2), null);

        var count = LayoutEngine.Generate([Set(Blocks(3)), landscape], canvas);

        Assert.Equal(2, count);
        Assert.Equal([(Width, Height), (Height, Width)], canvas.Pages.Select(page => (page.Width, page.Height)));
    }

    [Fact]
    public void PageNumbersCountThroughTheDocument()
    {
        var big = new TestStack("Stack", [new FixedBlock("Big", 300, 800, Blue)]);

        var error = Assert.Throws<LayoutException>(() => LayoutEngine.Generate([Set(Blocks(10)), Set(big)], new RecordingCanvas()));

        Assert.Equal("Page 3 > Content > Stack > Big", error.ElementPath);
    }

    [Fact]
    public void AHeaderThatDoesntFitNamesIt()
    {
        var error = Assert.Throws<LayoutException>(
            () => LayoutEngine.Generate([Set(Blocks(3), header: new FixedBlock("Tall", 495, 800, Black))], new RecordingCanvas()));

        Assert.Equal("Page 1 > Header > Tall", error.ElementPath);
        Assert.Equal((495.0, 742.0), (error.AvailableWidth, error.AvailableHeight));
        Assert.Equal(
            "Page 1 > Header > Tall: the header must fit in full, because it repeats on every page. The space is 495 × 742 pt, and it needs 495 × 800 pt.",
            error.Message);
    }

    [Fact]
    public void AFooterThatDoesntFitNamesIt()
    {
        var error = Assert.Throws<LayoutException>(
            () => LayoutEngine.Generate([Set(Blocks(3), footer: new FixedBlock("Tall", 495, 740, Black))], new RecordingCanvas()));

        Assert.Equal("Page 1 > Footer > Tall", error.ElementPath);
        Assert.Equal((495.0, 732.0), (error.AvailableWidth, error.AvailableHeight));
        Assert.StartsWith("Page 1 > Footer > Tall: the footer must fit in full", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ContentThatCanNeverFitNamesTheInnermostElement()
    {
        var content = new TestStack("Stack", [.. Enumerable.Range(1, 7).Select(i => new FixedBlock($"Block {i}", 200, 100, Blue)), new FixedBlock("Big", 300, 800, Blue)]);

        var error = Assert.Throws<LayoutException>(() => LayoutEngine.Generate([Set(content)], new RecordingCanvas()));

        Assert.Equal("Page 2 > Content > Stack > Big", error.ElementPath);
        Assert.Equal((495.0, 722.0), (error.AvailableWidth, error.AvailableHeight));
        Assert.Equal("Page 2 > Content > Stack > Big: it can never fit. The space is 495 × 722 pt, and it needs 300 × 800 pt.", error.Message);
    }

    [Fact]
    public void ContentThatSplitsWithoutAdvancingThrows()
    {
        var content = new TestStack("Stack", [new StallingBlock("Stalling")]);

        var error = Assert.Throws<LayoutException>(() => LayoutEngine.Generate([Set(content)], new RecordingCanvas()));

        Assert.Equal("Page 1 > Content > Stack > Stalling", error.ElementPath);
        Assert.StartsWith("Page 1 > Content > Stack > Stalling: it split across pages but drew nothing of itself on this page.", error.Message, StringComparison.Ordinal);
    }

    // A child whose draw breaks the contract by not advancing still finishes, and the stack moving past it is progress:
    // the next block goes to the next page, not into an error.
    [Fact]
    public void MovingPastAFinishedChildCountsAsProgress()
    {
        var content = new TestStack("Stack", [new FixedBlock("Spacer", 495, 50, Blue, advances: false), new FixedBlock("Block", 200, 700, Blue)]);

        var count = LayoutEngine.Generate([Set(content)], new RecordingCanvas());

        Assert.Equal(2, count);
    }

    [Fact]
    public void AnErrorReportsTheSpaceTheElementHad()
    {
        var content = new TestStack("Stack", [new TestInset("Inset", 200, new FixedBlock("Big", 400, 100, Blue))]);

        var error = Assert.Throws<LayoutException>(() => LayoutEngine.Generate([Set(content)], new RecordingCanvas()));

        Assert.Equal("Page 1 > Content > Stack > Inset > Big", error.ElementPath);
        Assert.Equal((295.0, 722.0), (error.AvailableWidth, error.AvailableHeight));
        Assert.Equal("Page 1 > Content > Stack > Inset > Big: it can never fit. The space is 295 × 722 pt, and it needs 400 × 100 pt.", error.Message);
    }

    [Fact]
    public void AStallReportsTheSpaceTheElementHad()
    {
        var content = new TestStack("Stack", [new TestInset("Inset", 100, new StallingBlock("Stalling"))]);

        var error = Assert.Throws<LayoutException>(() => LayoutEngine.Generate([Set(content)], new RecordingCanvas()));

        Assert.Equal("Page 1 > Content > Stack > Inset > Stalling", error.ElementPath);
        Assert.Equal((395.0, 722.0), (error.AvailableWidth, error.AvailableHeight));
    }

    // Tools that read a page's stream in order, such as screen readers on untagged files, then meet the header first.
    [Fact]
    public void TheHeaderIsWrittenBeforeTheContentAndTheFooterAfter()
    {
        var canvas = new RecordingCanvas();
        var header = new FixedBlock("Head", 495, 10, Black);
        var footer = new FixedBlock("Foot", 495, 10, Grey);

        LayoutEngine.Generate([Set(Blocks(3), header, footer, new RgbColor(1, 1, 0.8))], canvas);

        var colours = Assert.Single(canvas.Pages).Calls.Select(call => call.Color).ToList();
        Assert.Equal([new RgbColor(1, 1, 0.8), Black, Blue, Blue, Blue, Grey], colours);
    }

    [Fact]
    public void WithoutAPageCountThereIsOnePass()
    {
        var probe = new PageCountBlock("Probe", _ => 10, showsPageCount: false);

        LayoutEngine.Generate([Set(Blocks(10), footer: probe)], new RecordingCanvas());

        Assert.Equal([(1, 1, true), (2, 2, true)], probe.Shown);
    }

    // A page's own label needs no layout pass, so a restart alone adds none (P3.9 plan, ruling 6).
    [Fact]
    public void ARestartAloneRunsNoLayoutPass()
    {
        var first = new PageProbe("First", _ => 10);
        var second = new PageProbe("Second", _ => 10);

        LayoutEngine.Generate(
            [Set(Blocks(10), footer: first), new PageSet(Width, Height, Margins, null, Head(), Blocks(1), second, restart: new NumberingRestart(NumberFormat.LowerRoman, 1))],
            new RecordingCanvas());

        Assert.All(first.Shown, shown => Assert.True(shown.Render));
        Assert.Equal([(1, 1, true, false, true)], second.Shown);
    }

    // PN-03: the canvas hears where each run starts, right after its first page begins (P3.9 plan, ruling 8).
    [Fact]
    public void EachRunsFirstPageIsLabelled()
    {
        var canvas = new RecordingCanvas();

        LayoutEngine.Generate(
            [
                new PageSet(Width, Height, Margins, null, Head(), Blocks(10), Foot(), restart: new NumberingRestart(NumberFormat.LowerRoman, 1)),
                new PageSet(Width, Height, Margins, null, Head(), Blocks(1), Foot(), restart: new NumberingRestart(NumberFormat.Decimal, 1)),
            ],
            canvas);

        Assert.Equal(3, canvas.Pages.Count);
        Assert.Equal([("LowerRoman", 1)], Labels(canvas.Pages[0]));
        Assert.Empty(Labels(canvas.Pages[1]));
        Assert.Equal([("Decimal", 1)], Labels(canvas.Pages[2]));
        Assert.Equal("Labels", canvas.Pages[0].Calls[0].Kind);
        Assert.Equal("Labels", canvas.Pages[2].Calls[0].Kind);
    }

    [Fact]
    public void WithoutARestartNoPageIsLabelled()
    {
        var canvas = new RecordingCanvas();

        LayoutEngine.Generate([Set(Blocks(10)), Set(Blocks(1))], canvas);

        Assert.DoesNotContain(canvas.Pages.SelectMany(page => page.Calls), call => call.Kind == "Labels");
    }

    [Fact]
    public void TheFirstLayoutPassShowsThePageNumber() => Assert.Equal([(1, 1, false), (2, 2, false)], CountedTwoPages()[..2]);

    [Fact]
    public void LaterPassesShowTheCountBefore() => Assert.Equal([(1, 2, false), (2, 2, false)], CountedTwoPages()[2..4]);

    [Fact]
    public void TheRenderPassShowsTheFinalCount() => Assert.Equal([(1, 2, true), (2, 2, true)], CountedTwoPages()[4..]);

    [Fact]
    public void TheTreeIsResetBeforeEveryPass()
    {
        var canvas = new RecordingCanvas();

        LayoutEngine.Generate([Set(Blocks(10), footer: new PageCountBlock("Count", _ => 10))], canvas);

        Assert.Equal([7, 3], canvas.Pages.Select(page => page.Calls.Count(call => call.Color == Blue)));
    }

    [Fact]
    public void ACountThatKeepsChangingTheLayoutThrowsAfterThreePasses()
    {
        // An odd count makes the block 200 high, so the stack needs two pages; an even one makes it 100, so it needs one.
        var count = new PageCountBlock("Count", count => count % 2 == 1 ? 200 : 100);
        var content = new TestStack("Stack", [count, new FixedBlock("Block", 200, 600, Blue)]);

        var error = Assert.Throws<LayoutException>(() => LayoutEngine.Generate([Set(content)], new RecordingCanvas()));

        // Three layout passes, each drawing the block once on page 1, and no fourth.
        Assert.Equal([(1, 1, false), (1, 2, false), (1, 1, false)], count.Shown);
        Assert.Equal("Document", error.ElementPath);
        Assert.True(double.IsNaN(error.AvailableWidth) && double.IsNaN(error.AvailableHeight));
        Assert.Equal("Document: the page count keeps changing the layout: the passes ended with 2, 1 and 2 pages.", error.Message);
    }

    // A footer hidden on the last page only gives that page room, so the second layout pass ends where the first did
    // (spec CO-04): with a header of 10 and the footer of 22, 7 blocks fit a page, so 16 take three.
    [Fact]
    public void AFooterHiddenOnTheLastPageSettlesInTwoPasses()
    {
        var probe = new PageProbe("Probe", page => page.IsLast ? 0 : 22);

        var count = LayoutEngine.Generate([InfoSet(Blocks(16), Head(), probe)], new RecordingCanvas());

        Assert.Equal(3, count);
        Assert.Equal(6, probe.Shown.Count(shown => !shown.Render));
        Assert.Equal([(1, 3, true, false, true), (2, 3, false, false, true), (3, 3, false, true, true)], probe.Shown.Where(shown => shown.Render));
    }

    [Fact]
    public void IsLastComesFromThePassBefore()
    {
        var probe = new PageProbe("Probe", page => page.IsLast ? 0 : 22);

        LayoutEngine.Generate([InfoSet(Blocks(16), Head(), probe)], new RecordingCanvas());

        Assert.Equal([(1, 1, true, false, false), (2, 2, false, false, false), (3, 3, false, false, false)], probe.Shown[..3]);
    }

    // The first pass shows each page its own number, so page 1 gets the short header and 7 blocks, and each later page
    // the tall one and 3: four pages. The second shows 4 everywhere, so 3 blocks a page: six. The third ends where the
    // second did.
    [Fact]
    public void AConditionOnTheCountSettlesInThreePasses()
    {
        var probe = new PageProbe("Probe", page => page.Count >= 2 ? 400 : 10);

        var count = LayoutEngine.Generate([InfoSet(Blocks(16), probe, Foot())], new RecordingCanvas());

        Assert.Equal(6, count);
        Assert.Equal(16, probe.Shown.Count(shown => !shown.Render));
        Assert.Equal(Enumerable.Range(1, 6).Select(n => (n, 6, n == 1, n == 6, true)), probe.Shown.Where(shown => shown.Render));
    }

    // Seven blocks fit a page without the footer. With it, on the page the pass before ended on, one block moves on, and
    // the next pass, with that page no longer last, fits them all again.
    [Fact]
    public void AFooterOnlyOnTheLastPageNeverSettles()
    {
        var probe = new PageProbe("Probe", page => page.IsLast ? 100 : 0);

        var error = Assert.Throws<LayoutException>(() => LayoutEngine.Generate([InfoSet(Blocks(7), null, probe)], new RecordingCanvas()));

        Assert.Equal("Document: the page count keeps changing the layout: the passes ended with 1, 2, 1 and 2 pages.", error.Message);
        Assert.Equal(6, probe.Shown.Count);
        Assert.DoesNotContain(probe.Shown, shown => shown.Render);
    }

    // The first set swings between one page and two, and the second, whose header is tall only on page 2, between two
    // and one, so the count stays 3.
    [Fact]
    public void ASetWhoseLastPageSwingsIsNamed()
    {
        var first = InfoSet(Blocks(7), null, new PageProbe("Last", page => page.IsLast ? 100 : 0));
        var second = InfoSet(Blocks(5), new PageProbe("Second", page => page.Number == 2 ? 400 : 10), null);

        var error = Assert.Throws<LayoutException>(() => LayoutEngine.Generate([first, second], new RecordingCanvas()));

        Assert.Equal("Document: the last page of page set 1 keeps changing the layout: the passes ended it on pages 1, 2, 1 and 2.", error.Message);
    }

    // With no page information, only the restart makes the passes compare the sets' last pages (P3.9 plan, ruling 6).
    // Seven blocks of 100 fit a page under a block of 10, and not under one of 100. The first run's block is tall for a
    // count of 1, so it swings between two pages and one; the second run's is tall for 2, so it swings between two pages
    // and three, and the count stays 4.
    [Fact]
    public void WithARestartASetWhoseLastPageSwingsIsNamed()
    {
        var first = CountedBlocks(new PageCountBlock("First", count => count == 1 ? 100 : 10), 7);
        var second = CountedBlocks(new PageCountBlock("Second", count => count == 2 ? 100 : 10), 14);

        var error = Assert.Throws<LayoutException>(() => LayoutEngine.Generate(
            [Set(first), new PageSet(Width, Height, Margins, null, Head(), second, Foot(), restart: new NumberingRestart(NumberFormat.Decimal, 1))],
            new RecordingCanvas()));

        Assert.Equal("Document: the last page of page set 1 keeps changing the layout: the passes ended it on pages 2, 1 and 2.", error.Message);
    }

    [Fact]
    public void TheCanvasOpensOnlyAfterThePassesSettle()
    {
        var opened = 0;
        ICanvas Open()
        {
            opened++;
            return new RecordingCanvas();
        }

        Assert.Throws<LayoutException>(() => LayoutEngine.Generate([InfoSet(Blocks(7), null, new PageProbe("Probe", page => page.IsLast ? 100 : 0))], Open));
        Assert.Equal(0, opened);

        LayoutEngine.Generate([InfoSet(Blocks(16), Head(), new PageProbe("Probe", page => page.IsLast ? 0 : 22))], Open);
        Assert.Equal(1, opened);
    }

    // Each page is told its own tally and the tally before it from the pass before (spec CO-04): 7 blocks fit a page, so
    // 16 give 7, 7 and 2.
    [Fact]
    public void ATallyComesFromThePassBefore()
    {
        var probe = new TallyProbe("Probe", "n", _ => 10);

        var count = LayoutEngine.Generate([InfoSet(Tallied(16), Head(), probe)], new RecordingCanvas());

        Assert.Equal(3, count);
        Assert.Equal(6, probe.Shown.Count(shown => !shown.Render));
        Assert.Equal([(1, 0m, 0m, false), (2, 0m, 0m, false), (3, 0m, 0m, false)], probe.Shown[..3]);
        Assert.Equal([(1, 7m, 0m, true), (2, 7m, 7m, true), (3, 2m, 14m, true)], probe.Shown.Where(shown => shown.Render));
    }

    // A footer that grows when its page's tally is 7 leaves room for 6 blocks, which makes the tally 6, which shrinks it.
    [Fact]
    public void ATallyThatKeepsChangingTheLayoutIsNamed()
    {
        var probe = new TallyProbe("Probe", "n", page => page.Tally("n") == 7 ? 100 : 10);

        var error = Assert.Throws<LayoutException>(() => LayoutEngine.Generate([InfoSet(Tallied(16), Head(), probe)], new RecordingCanvas()));

        Assert.Equal("Document: the tally 'n' of page 1 keeps changing the layout: the passes ended it at 7, 6, 7 and 6.", error.Message);
    }

    [Fact]
    public void ATallyOverflowingBeforeAPageIsNamed()
    {
        var probe = new TallyProbe("Probe", "n", _ => 10);

        var error = Assert.Throws<LayoutException>(() => LayoutEngine.Generate([InfoSet(Tallied(3, 700, decimal.MaxValue), Head(), probe)], new RecordingCanvas()));

        Assert.Equal("Document: the tally 'n' overflows a decimal before page 3.", error.Message);
    }

    private static TestStack Tallied(int count, double height = 100, decimal amount = 1) =>
        new("Stack", Enumerable.Range(1, count).Select(i => new TallyBlock($"Block {i}", height, "n", amount)));

    private static List<(string? Format, int Start)> Labels(RecordedPage page) =>
        [.. page.Calls.Where(call => call.Kind == "Labels").Select(call => (call.Name, call.Level))];

    private static PageSet InfoSet(Element content, Element? header, Element? footer) =>
        new(Width, Height, Margins, null, header, content, footer, usesPageInfo: true);

    private static FixedBlock Head() => new("Head", 495, 10, Grey);

    private static FixedBlock Foot() => new("Foot", 495, 10, Grey);

    private static PageSet Set(Element content, Element? header = null, Element? footer = null, RgbColor? background = null) =>
        new(Width, Height, Margins, background, header ?? new FixedBlock("Head", 495, 10, Grey), content, footer ?? new FixedBlock("Foot", 495, 10, Grey));

    private static TestStack Blocks(int count) =>
        new("Stack", Enumerable.Range(1, count).Select(i => new FixedBlock($"Block {i}", 200, 100, Blue)));

    /// <summary><paramref name="count"/>, then <paramref name="blocks"/> blocks of 100.</summary>
    private static TestStack CountedBlocks(PageCountBlock count, int blocks) =>
        new("Stack", [count, .. Enumerable.Range(1, blocks).Select(i => new FixedBlock($"Block {i}", 200, 100, Blue))]);

    /// <summary>Two pages of content with a page-count footer: what it was shown in each pass, in order.</summary>
    private static (int Page, int Count, bool Render)[] CountedTwoPages()
    {
        var count = new PageCountBlock("Count", _ => 10);
        LayoutEngine.Generate([Set(Blocks(10), footer: count)], new RecordingCanvas());
        return [.. count.Shown];
    }
}
