using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Elements;

// A grid's rows and bands (spec TB-03, TB-04): a band joins the rows a row span crosses, and bands that share a row merge.
public sealed class TableGridTests
{
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly TableColumns Two = new([new(RowItemKind.Fixed, 100), new(RowItemKind.Fixed, 100)]);

    // a b / c d / c e / f e / g h: c spans rows 1 and 2, and e rows 2 and 3, so rows 1 to 3 are one band.
    [Fact]
    public void BandsJoinTheRowsASpanCrosses()
    {
        var grid = new TableGrid(Two, [Cell(), Cell(), Cell(2), Cell(), Cell(2), Cell(), Cell(), Cell()], row => row);
        var cut = new TableGrid(Two, [Cell(3), Cell()], row => row);

        Assert.Equal(5, grid.Rows.Count);
        Assert.Equal([new TableBand(0, 0), new TableBand(1, 3), new TableBand(4, 4)], grid.Bands);
        Assert.Equal([new TableBand(0, 0)], cut.Bands);
    }

    private static TableCell Cell(int rowSpan = 1) => new(new SpaceProbe("Probe", 10, 10, Blue), 1, rowSpan);
}
