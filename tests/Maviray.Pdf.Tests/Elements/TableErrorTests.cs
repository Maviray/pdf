using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Elements;

// A table that can never fit says why (spec TB-05, TB-06; P2.7 plan, rulings 1 to 3). Each is the only content of pages
// of 595 × 842 with margins of 50, so the space is 495 × 742.
public sealed class TableErrorTests
{
    private static readonly RgbColor Blue = new(0, 0, 1);

    [Fact]
    public void HeaderAndFooterRowsTallerThanThePage()
    {
        var both = new Table([Fixed(100)], [Cell(Probe(10, 700))], [Cell(Probe(10, 10))], [Cell(Probe(10, 50))]);
        var footer = new Table([Fixed(100)], [], [Cell(Probe(10, 10))], [Cell(Probe(10, 750))]);

        Assert.Equal(
            "Page 1 > Content > Table > Header: the header and footer rows need 750 pt, and the space is 742 pt.",
            Error(both).Message);
        Assert.Equal("Page 1 > Content > Table > Footer: the footer rows need 750 pt, and the space is 742 pt.", Error(footer).Message);
    }

    // Rows 1 to 3 take 30 of the 700 pt below the header on page 1, and rows 4 to 6 move to page 2, where they still
    // don't fit: the tall cell grows row 6 to 804.
    [Fact]
    public void ABandTallerThanThePage()
    {
        var cells = Enumerable.Range(0, 6).Select(_ => Cell(Probe(10, 10)))
            .Append(Cell(new FixedBlock("Tall", 10, 812, Blue), 1, 3))
            .Concat(Enumerable.Range(0, 3).Select(_ => Cell(Probe(10, 4))));
        var table = new Table([Fixed(100), Fixed(100)], [Cell(Probe(10, 42)), Cell(Probe(10, 42))], cells, []);

        var error = Error(table);

        Assert.Equal(
            "Page 2 > Content > Table > Row 4: rows 4 to 6 are held together by a row span and need 812 pt, and the space is 700 pt.",
            error.Message);
        Assert.Equal(700, error.AvailableHeight);
    }

    [Fact]
    public void TheHeaderAndFooterLeaveTheFirstRowNoRoom()
    {
        var crowded = new Table([Fixed(100)], [Cell(Probe(10, 700))], [Cell(new FixedBlock("Row", 10, 20, Blue))], [Cell(Probe(10, 30))]);
        var big = new Table([Fixed(100)], [Cell(Probe(10, 42))], [Cell(new FixedBlock("Big", 10, 800, Blue))], []);

        Assert.Equal(
            "Page 1 > Content > Table > Header: the header and footer rows need 730 pt of the 742 pt, and row 1 can't place anything in the 12 pt left.",
            Error(crowded).Message);
        Assert.Equal(
            "Page 1 > Content > Table > Row 1 > Cell 1 > Big: it can never fit. The space is 100 × 700 pt, and it needs 10 × 800 pt.",
            Error(big).Message);
    }

    // The band would fit below a page's top, and the header and footer are why it doesn't (P2.7 review).
    [Fact]
    public void TheHeaderAndFooterLeaveABandNoRoom()
    {
        var table = new Table(
            [Fixed(100), Fixed(100)],
            [Cell(Probe(10, 700))],
            [Cell(Probe(10, 50), 1, 2), Cell(Probe(10, 10)), Cell(Probe(10, 10))],
            [Cell(Probe(10, 30))]);

        Assert.Equal(
            "Page 1 > Content > Table > Header: the header and footer rows need 730 pt of the 742 pt, and rows 1 to 2 are held together by a row span and need 50 pt in the 12 pt left.",
            Error(table).Message);
    }

    [Fact]
    public void ACellThatCanNeverFitInAHeaderIsNamed()
    {
        var table = new Table(
            [Fixed(100), Fixed(100), Fixed(100)],
            [Cell(Probe(10, 10), 2), Cell(new FixedBlock("Wide", 200, 10, Blue))],
            [],
            []);

        Assert.Equal(
            "Page 1 > Content > Table > Header > Row 1 > Cell 3 > Wide: it can never fit. The space is 100 × 742 pt, and it needs 200 × 10 pt.",
            Error(table).Message);
    }

    [Fact]
    public void APageBreakInRowsThatNeverSplitIsNamed()
    {
        var footer = new Table([Fixed(100)], [], [Cell(Probe(10, 10))], [Cell(new PageBreak())]);
        var band = new Table([Fixed(100), Fixed(100)], [], [Cell(new PageBreak(), 1, 2), Cell(Probe(10, 10)), Cell(Probe(10, 10))], []);

        Assert.Equal(
            "Page 1 > Content > Table > Footer > Row 1 > Cell 1 > PageBreak: it splits, and a table's footer rows never split.",
            Error(footer).Message);
        Assert.Equal(
            "Page 1 > Content > Table > Row 1 > Cell 1 > PageBreak: it splits, and rows 1 to 2 are held together by a row span.",
            Error(band).Message);
    }

    private static LayoutException Error(Element content) => Assert.Throws<LayoutException>(() =>
        LayoutEngine.Generate([new PageSet(595, 842, new Margins(50, 50, 50, 50), null, null, content, null)], new RecordingCanvas()));

    private static TableCell Cell(Element content, int columnSpan = 1, int rowSpan = 1) => new(content, columnSpan, rowSpan);

    private static SpaceProbe Probe(double width, double height) => new("Probe", width, height, Blue);

    private static TableColumn Fixed(double width) => new(RowItemKind.Fixed, width);
}
