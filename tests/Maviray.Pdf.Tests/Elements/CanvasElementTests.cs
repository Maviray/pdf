using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Layout;

namespace Maviray.Pdf.Tests.Elements;

// The Canvas element (spec VG-04; P2.21 plan, ruling 7) on pages of 595 x 842 with margins of 50: a fixed size, paging
// like an image, an error with its path where it can never fit, and drawn at the top left of its space.
public sealed class CanvasElementTests
{
    [Fact]
    public void ItMeasuresItsSize()
    {
        var measurement = Canvas(100, 50, scale: 2).Measure(new Size(495, 742), new PageContext(1, 1, isRenderPass: true));

        Assert.Equal((Fit.Full, new Size(200, 100)), (measurement.Fit, measurement.Size));
    }

    [Fact]
    public void ATallCanvasMovesToTheNextPage()
    {
        var pages = Draw(new Column([new FixedBlock("A", 100, 700, new Maviray.Pdf.Writer.RgbColor(0, 0, 0)), Canvas(100, 100)], 0));

        Assert.DoesNotContain(pages[0], call => call.Kind == "Vector");
        Assert.Single(pages[1], call => call.Kind == "Vector");
    }

    [Fact]
    public void ACanvasThatCanNeverFitThrowsWithItsPath()
    {
        var tall = Assert.Throws<LayoutException>(() => Draw(Canvas(100, 900)));
        var wide = Assert.Throws<LayoutException>(() => Draw(new Row([new RowItem(RowItemKind.Fixed, 300, Canvas(600, 50))], 0)));

        Assert.EndsWith("Canvas", tall.ElementPath, StringComparison.Ordinal);
        Assert.EndsWith("Canvas", wide.ElementPath, StringComparison.Ordinal);
    }

    [Fact]
    public void ItDrawsAtTheTopLeftOfItsSpace()
    {
        var call = Assert.Single(Draw(new Align(HorizontalAlignment.Right, null, Canvas(100, 50)))[0], call => call.Kind == "Vector");

        Assert.Equal((445.0, 50.0, 100.0, 50.0), (call.X, call.Y, call.Width, call.Height));
        Assert.NotNull(call.Drawing);
    }

    [Fact]
    public void ItSatisfiesTheElementContract() =>
        ElementContract.Check(() => Canvas(100, 100), new Size(495, 742), new Size(495, 60), new Size(80, 742));

    private static CanvasElement Canvas(double width, double height, double scale = 1) => new(new VectorDrawing(width, height, scale, []));

    private static List<List<CanvasCall>> Draw(Element content)
    {
        var canvas = new RecordingCanvas();
        LayoutEngine.Generate([new PageSet(595, 842, new Margins(50, 50, 50, 50), null, null, content, null)], canvas);
        return [.. canvas.Pages.Select(page => page.Calls.ToList())];
    }
}
