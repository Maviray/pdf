using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Text;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Layout;

// Wrap in the engine (spec FL-02; P3.22 plan, rulings 3 and 7), on pages 520 x 140 with margins of 10: the space is
// 500 x 120 from (10, 10). Unless a test says otherwise, the wrap holds ten Blue blocks 150 x 40, with spacings of 10,
// so three go to a line, 470 wide, and two lines to a page.
public sealed class WrapPagingTests
{
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly RgbColor Red = new(1, 0, 0);

    [Fact]
    public void LinesThatDontFitMoveToTheNextPageWhole()
    {
        var canvas = Generate(Make(Blocks(10, 150, 40)));

        Assert.Equal(2, canvas.Pages.Count);
        Assert.Equal([(10.0, 10.0), (170, 10), (330, 10), (10, 60), (170, 60), (330, 60)], Drawn(canvas.Pages[0], Blue));
        Assert.Equal([(10.0, 10.0), (170, 10), (330, 10), (10, 60)], Drawn(canvas.Pages[1], Blue));
    }

    [Fact]
    public void AJustifiedLineThatEndsAPageIsSpread()
    {
        var canvas = Generate(Make(Blocks(10, 150, 40), TextAlignment.Justify));

        Assert.Equal([(10.0, 10.0), (185, 10), (360, 10), (10, 60), (185, 60), (360, 60)], Drawn(canvas.Pages[0], Blue));
        Assert.Equal([(10.0, 10.0), (185, 10), (360, 10), (10, 60)], Drawn(canvas.Pages[1], Blue));
    }

    [Fact]
    public void InAColumnTheWrapFollowsTheItemAbove()
    {
        var canvas = Generate(new Column([new FixedBlock("Top", 500, 50, Red), Make(Blocks(10, 150, 40))], 0));

        Assert.Equal(3, canvas.Pages.Count);
        Assert.Equal([(10.0, 60.0), (170, 60), (330, 60)], Drawn(canvas.Pages[0], Blue));
        Assert.Equal([(10.0, 10.0), (170, 10), (330, 10), (10, 60), (170, 60), (330, 60)], Drawn(canvas.Pages[1], Blue));
        Assert.Equal([(10.0, 10.0)], Drawn(canvas.Pages[2], Blue));
    }

    [Fact]
    public void UnderAutoHeightAPageIsAsTallAsItsLines()
    {
        var canvas = Generate(Make(Blocks(7, 150, 40)), autoHeight: true);

        Assert.Equal([(520.0, 110.0), (520, 60)], canvas.Pages.Select(page => (page.Width, page.Height)));
        Assert.Equal([(10.0, 10.0), (170, 10), (330, 10), (10, 60), (170, 60), (330, 60)], Drawn(canvas.Pages[0], Blue));
        Assert.Equal([(10.0, 10.0)], Drawn(canvas.Pages[1], Blue));
    }

    [Fact]
    public void NestedInColumnsTheLinesFillEachColumnInTurn()
    {
        // Columns 240 wide, at x 10 and 270: two blocks of 115 to a line, and two lines to a column.
        var canvas = Generate(new Columns(2, 20, Make(Blocks(14, 115, 40))));

        Assert.Equal(2, canvas.Pages.Count);
        Assert.Equal(
            [(10.0, 10.0), (135, 10), (10, 60), (135, 60), (270, 10), (395, 10), (270, 60), (395, 60)],
            Drawn(canvas.Pages[0], Blue));
        Assert.Equal([(10.0, 10.0), (135, 10), (10, 60), (135, 60), (270, 10), (395, 10)], Drawn(canvas.Pages[1], Blue));
    }

    [Fact]
    public void AWrapInAFooterRepeatsOnEveryPage()
    {
        var footer = new Wrap(
            [new FixedBlock("Tag", 100, 10, Red), new FixedBlock("Tag", 100, 10, Red), new FixedBlock("Tag", 100, 10, Red)],
            10,
            0,
            TextAlignment.Left,
            VerticalAlignment.Top);

        var canvas = Generate(new SplittingBlock("Lines", 500, 10, 30, Blue), footer);

        Assert.Equal(3, canvas.Pages.Count);
        Assert.All(canvas.Pages, page => Assert.Equal([(10.0, 120.0), (120, 120), (230, 120)], Drawn(page, Red)));
    }

    [Fact]
    public void ALineTooTallForAnEmptyPageThrows()
    {
        var error = Assert.Throws<LayoutException>(
            () => Generate(Make([new FixedBlock("A", 100, 20, Blue), new FixedBlock("Tall", 100, 200, Blue)])));

        Assert.Equal("Page 1 > Content > Wrap: it can never fit. The space is 500 \u00D7 120 pt, and it needs 500 \u00D7 200 pt.", error.Message);
    }

    [Fact]
    public void ATallLineAfterOthersThrowsOnItsPage()
    {
        var error = Assert.Throws<LayoutException>(
            () => Generate(Make([new FixedBlock("A", 400, 20, Blue), new FixedBlock("Tall", 400, 200, Blue)])));

        Assert.Equal("Page 2 > Content > Wrap: it can never fit. The space is 500 \u00D7 120 pt, and it needs 500 \u00D7 200 pt.", error.Message);
    }

    [Fact]
    public void AnItemsErrorNamesItsPath()
    {
        var error = Assert.Throws<LayoutException>(
            () => Generate(Make([new FixedBlock("A", 100, 10, Blue), new FixedBlock("Wide", 600, 10, Blue)])));

        Assert.Equal(
            "Page 1 > Content > Wrap > Item 2 > Wide: an item of a wrap must fit in full, because it is set in a line whole. The space is 500 \u00D7 \u221E pt, and it needs 600 \u00D7 10 pt.",
            error.Message);
    }

    private static Wrap Make(IEnumerable<Element> items, TextAlignment alignment = TextAlignment.Left) =>
        new(items, 10, 10, alignment, VerticalAlignment.Top);

    private static FixedBlock[] Blocks(int count, double width, double height) =>
        [.. Enumerable.Range(0, count).Select(_ => new FixedBlock("Block", width, height, Blue))];

    private static RecordingCanvas Generate(Element content, Element? footer = null, bool autoHeight = false)
    {
        var canvas = new RecordingCanvas();
        LayoutEngine.Generate([new PageSet(520, 140, new Margins(10, 10, 10, 10), null, null, content, footer, autoHeight: autoHeight)], canvas);
        return canvas;
    }

    private static List<(double X, double Y)> Drawn(RecordedPage page, RgbColor color) =>
        [.. page.Calls.Where(call => call.Color == color).Select(call => (call.X, call.Y))];
}
