using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Layout;

// When content can't be kept together (spec TB-08 and TB-12): a page whose content is None is measured again with
// keep-together relaxed, for that page only, one element at a time: the one that can't fit, then the next, and every one
// when a table's header or row is why. Each KeepTogether or RequireSpace that splits there raises KeepTogetherBroken once.
// Pages are 595 × 842 with margins of 50, so the space is 495 × 742, and 74 lines of 10 fit on a page.
public sealed class KeepTogetherPagingTests
{
    private const string SplitMessage = "its content doesn't fit on one page, so it splits across pages.";
    private static readonly RgbColor Red = new(1, 0, 0);
    private static readonly RgbColor Blue = new(0, 0, 1);

    [Fact]
    public void ContentThatCantBeKeptTogetherSplitsAndIsReported()
    {
        var (pages, diagnostics) = Generate(new KeepTogether(Lines(100)));

        Assert.Equal([74, 26], pages.Select(page => page.Count));
        Assert.Equal([(DiagnosticKind.KeepTogetherBroken, "Page 1 > Content > KeepTogether", 1, SplitMessage)], diagnostics);
    }

    // If relaxing lasted, Next would split on page 2, where 482 pt are left of the 500 it needs.
    [Fact]
    public void RelaxingLastsOnePage()
    {
        var (pages, diagnostics) = Generate(new Column([new KeepTogether(Lines(100)), new KeepTogether(new SplittingBlock("Next", 100, 10, 50, Blue))], 0));

        Assert.Equal([74, 26, 50], pages.Select(page => page.Count));
        Assert.Single(diagnostics);
    }

    [Fact]
    public void ContentThatStillDoesntFitFailsAsBefore()
    {
        var error = Assert.Throws<LayoutException>(() => Generate(new KeepTogether(new FixedBlock("Big", 10, 800, Blue))));

        Assert.Equal("Page 1 > Content > KeepTogether > Big: it can never fit. The space is 495 × 742 pt, and it needs 10 × 800 pt.", error.Message);
    }

    [Fact]
    public void NestedOnesThatCantFitBothSplit()
    {
        var (pages, diagnostics) = Generate(new KeepTogether(new Column([new KeepTogether(Lines(100))], 0)));

        Assert.Equal(2, pages.Count);
        Assert.Equal(
            ["Page 1 > Content > KeepTogether", "Page 1 > Content > KeepTogether > Column > Item 1 > KeepTogether"],
            diagnostics.Select(diagnostic => diagnostic.Path));
    }

    // The inner 10 lines don't fit below the 70, but they fit on page 2, so they move there whole (TB-12).
    [Fact]
    public void AGroupInsideOneThatSplitsMovesOnWhole()
    {
        var (pages, diagnostics) = Generate(new KeepTogether(new Column([Lines(70), new KeepTogether(Lines(10))], 0)));

        Assert.Equal([70, 10], pages.Select(page => page.Count));
        Assert.Equal([(DiagnosticKind.KeepTogetherBroken, "Page 1 > Content > KeepTogether", 1, SplitMessage)], diagnostics);
    }

    [Fact]
    public void AHeadingInsideOneThatSplitsMovesOn()
    {
        var (pages, diagnostics) = Generate(new KeepTogether(new Column([Lines(70), new RequireSpace(60, Lines(10))], 0)));

        Assert.Equal([70, 10], pages.Select(page => page.Count));
        Assert.Equal("Page 1 > Content > KeepTogether", Assert.Single(diagnostics).Path);
    }

    [Fact]
    public void AGroupBesideOneThatSplitsStaysWhole()
    {
        var row = new Row(
            [
                new RowItem(RowItemKind.Flex, 1, new KeepTogether(Lines(100))),
                new RowItem(RowItemKind.Flex, 1, new Column([Lines(70), new KeepTogether(Lines(10))], 0)),
            ],
            0);

        var (pages, diagnostics) = Generate(row);

        Assert.Equal([74 + 70, 26 + 10], pages.Select(page => page.Count));
        Assert.Equal("Page 1 > Content > Row > Flex 1 > KeepTogether", Assert.Single(diagnostics).Path);
    }

    // The row's 720 pt fit a page, but not below the header. The table still passes the group's None up, so the group
    // is relaxed, and splits below the header (P2.10 review).
    [Fact]
    public void InATableAGroupThatFitsOnlyWithoutTheHeaderSplitsBelowIt()
    {
        var table = new Table(
            [new TableColumn(RowItemKind.Fixed, 100)],
            [new TableCell(new SpaceProbe("Head", 10, 40, Red))],
            [new TableCell(new KeepTogether(Lines(72)))],
            []);

        var (pages, diagnostics) = Generate(table);

        Assert.Equal([1 + 70, 1 + 2], pages.Select(page => page.Count));
        Assert.Equal("Page 1 > Content > Table > Row 1 > Cell 1 > KeepTogether", Assert.Single(diagnostics).Path);
    }

    // As in a Column: the inner 12 lines don't fit below the 60, but they fit on page 2, below the header or above the
    // footer, so they move there whole (P2.10 review).
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InATableWithAHeaderOrFooterAGroupInsideMovesOnWhole(bool header)
    {
        TableCell[] section = [new TableCell(new SpaceProbe(header ? "Head" : "Foot", 10, 40, Red))];
        var group = new KeepTogether(new Column([Lines(60), new KeepTogether(Lines(12))], 0));
        var table = new Table([new TableColumn(RowItemKind.Fixed, 100)], header ? section : [], [new TableCell(group)], header ? [] : section);

        var (pages, diagnostics) = Generate(table);

        Assert.Equal([1 + 60, 1 + 12], pages.Select(page => page.Count));
        Assert.Equal("Page 1 > Content > Table > Row 1 > Cell 1 > KeepTogether", Assert.Single(diagnostics).Path);
    }

    // An element that names itself as the source of its child's None hides the KeepTogether inside, which the loop then
    // can't find. Every element is relaxed, as TB-08 had it, so the content still splits rather than fail (TB-12).
    [Fact]
    public void WhenTheSourceCantBeRelaxedEveryElementIs()
    {
        var (pages, diagnostics) = Generate(new SourceHider(new KeepTogether(Lines(100))));

        Assert.Equal([74, 26], pages.Select(page => page.Count));
        Assert.Equal("Page 1 > Content > SourceHider > KeepTogether", Assert.Single(diagnostics).Path);
    }

    [Fact]
    public void ARequireSpaceNoPageHasIsReported()
    {
        var (pages, diagnostics) = Generate(new RequireSpace(900, Lines(100)));

        Assert.Equal([74, 26], pages.Select(page => page.Count));
        Assert.Equal(
            [(DiagnosticKind.KeepTogetherBroken, "Page 1 > Content > RequireSpace", 1, "it requires 900 pt, more than the page has for it, so its content starts here anyway.")],
            diagnostics);
    }

    // The RequireSpace has less than its height on the page, but its child fits, so it would never have been None.
    [Fact]
    public void OnARelaxedPageOneThatFitsIsNotReported()
    {
        var row = new Row(
            [
                new RowItem(RowItemKind.Flex, 1, new KeepTogether(Lines(100))),
                new RowItem(RowItemKind.Flex, 1, new KeepTogether(new FixedBlock("Small", 10, 100, Blue))),
                new RowItem(RowItemKind.Flex, 1, new RequireSpace(900, new FixedBlock("Small", 10, 100, Blue))),
            ],
            0);

        var diagnostics = Generate(row).Diagnostics;

        Assert.Equal("Page 1 > Content > Row > Flex 1 > KeepTogether", Assert.Single(diagnostics).Path);
    }

    // The RequireSpace has 402 pt and requires 300, but its blocks stop at 250. It takes its 300 on the relaxed page, so
    // it isn't reported as short (P2.8 review).
    [Fact]
    public void AMetRequireSpaceWhoseChildStopsShortIsNotReported()
    {
        var blocks = new Column([new FixedBlock("A", 10, 250, Blue), new FixedBlock("B", 10, 250, Blue)], 0);
        var content = new KeepTogether(new Column([Lines(34), new RequireSpace(300, blocks)], 0));

        var diagnostics = Generate(content).Diagnostics;

        Assert.Equal("Page 1 > Content > KeepTogether", Assert.Single(diagnostics).Path);
    }

    // After its first draw, each acts as its child, so another draw on a relaxed page reports nothing more.
    [Fact]
    public void EachReportsOnce()
    {
        var seen = new List<Diagnostic>();
        var page = new PageContext(1, 1, isRenderPass: true, new DiagnosticSink(seen.Add)).Relaxed();
        var space = new Size(495, 742);
        var keep = new KeepTogether(Lines(200));
        var require = new RequireSpace(900, Lines(200));

        for (var draw = 0; draw < 2; draw++)
        {
            _ = keep.Draw(space, NullCanvas.Instance, page);
            _ = require.Draw(space, NullCanvas.Instance, page);
        }

        Assert.Equal(["KeepTogether", "RequireSpace"], seen.Select(diagnostic => diagnostic.ElementPath[(diagnostic.ElementPath.LastIndexOf(' ') + 1)..]));
    }

    // Layout passes run first to find the page count, and only the render pass reports (L-14).
    [Fact]
    public void WithAPageCountItIsReportedOnce()
    {
        var (pages, diagnostics) = Generate(new Column([new PageCountBlock("Count", _ => 10), new KeepTogether(Lines(100))], 0));

        Assert.Equal([1, 74, 26], pages.Select(page => page.Count));
        Assert.Equal(2, Assert.Single(diagnostics).Page);
    }

    // Row 3 moves to page 2 whole, and can't be kept together below the header there.
    [Fact]
    public void InATableRowBelowTheHeaderItSplitsRelaxed()
    {
        var table = new Table(
            [new TableColumn(RowItemKind.Fixed, 100)],
            [new TableCell(new SpaceProbe("Head", 10, 40, Red))],
            [new TableCell(Probe(20)), new TableCell(Probe(20)), new TableCell(new KeepTogether(Lines(100)))],
            []);

        var (pages, diagnostics) = Generate(table);

        Assert.Equal([1 + 2, 1 + 70, 1 + 30], pages.Select(page => page.Count));
        Assert.All(pages, page => Assert.Equal(Red, page[0].Color));
        Assert.Equal(("Page 2 > Content > Table > Row 3 > Cell 1 > KeepTogether", 2), (Assert.Single(diagnostics).Path, diagnostics[0].Page));
    }

    [Fact]
    public void InARowsAutoItemItMovesTheRowWhole()
    {
        var row = new Row([new RowItem(RowItemKind.Auto, 0, new KeepTogether(Lines(20))), new RowItem(RowItemKind.Flex, 1, Probe(10))], 0);

        var (pages, diagnostics) = Generate(new Column([new FixedBlock("Top", 495, 600, Blue), row], 0));

        Assert.Equal([1, 20 + 1], pages.Select(page => page.Count));
        Assert.Empty(diagnostics);
    }

    [Fact]
    public void AroundALongTableTheHeaderStillHeadsEveryPage()
    {
        var table = new Table(
            [new TableColumn(RowItemKind.Fixed, 100)],
            [new TableCell(new SpaceProbe("Head", 10, 40, Red))],
            Enumerable.Range(0, 100).Select(_ => new TableCell(Probe(20))),
            []);

        var (pages, diagnostics) = Generate(new KeepTogether(table));

        Assert.Equal([1 + 35, 1 + 35, 1 + 30], pages.Select(page => page.Count));
        Assert.All(pages, page => Assert.Equal((Red, 50.0), (page[0].Color, page[0].Y)));
        Assert.Single(diagnostics);
    }

    /// <summary>Each page's calls, and the diagnostics as (kind, path, page, message).</summary>
    private static (List<List<CanvasCall>> Pages, List<(DiagnosticKind Kind, string Path, int Page, string Message)> Diagnostics) Generate(Element content)
    {
        var canvas = new RecordingCanvas();
        var seen = new List<Diagnostic>();
        LayoutEngine.Generate([new PageSet(595, 842, new Margins(50, 50, 50, 50), null, null, content, null)], canvas, new DiagnosticSink(seen.Add));
        return ([.. canvas.Pages.Select(page => page.Calls)], [.. seen.Select(d => (d.Kind, d.ElementPath, d.PageNumber, d.Message))]);
    }

    private static SplittingBlock Lines(int lines) => new("Lines", 100, 10, lines, Blue);

    private static SpaceProbe Probe(double height) => new("Probe", 10, height, Blue);
}
