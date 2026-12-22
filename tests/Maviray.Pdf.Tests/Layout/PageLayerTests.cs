using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Layout;

// The page layers of PG-01, on the recording canvas. Pages are 595 x 842 with margins of 50, and a header and a footer
// of 10, as in LayoutEngineTests. The layers cover the whole page, margins included, and take no space.
public sealed class PageLayerTests
{
    private const double Width = 595;
    private const double Height = 842;

    private static readonly Margins Margins = new(50, 50, 50, 50);
    private static readonly RgbColor Black = new(0, 0, 0);
    private static readonly RgbColor Grey = new(0.9, 0.9, 0.9);
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly RgbColor Yellow = new(1, 1, 0.8);
    private static readonly RgbColor Pale = new(0.9, 0.9, 1);
    private static readonly RgbColor Red = new(1, 0, 0);

    [Fact]
    public void TheLayersCoverThePageInOrder()
    {
        var canvas = new RecordingCanvas();

        LayoutEngine.Generate([Layered(Blocks(3), new SpaceProbe("Back", 10, 10, Pale), new SpaceProbe("Front", 10, 10, Red), Yellow)], canvas);

        var calls = Assert.Single(canvas.Pages).Calls;
        Assert.Equal<DeviceColor?>([Yellow, Pale, Grey, Blue, Blue, Blue, Grey, Red], calls.Select(call => call.Color));
        Assert.Equal(new CanvasCall("Rectangle", 0, 0, Width, Height, Yellow), calls[0]);
        Assert.Equal(new CanvasCall("Rectangle", 0, 0, Width, Height, Pale), calls[1]);
        Assert.Equal(new CanvasCall("Rectangle", 0, 0, Width, Height, Red), calls[^1]);
    }

    [Fact]
    public void TheLayersRepeatAndTakeNoSpace()
    {
        var canvas = new RecordingCanvas();

        LayoutEngine.Generate([Layered(Blocks(30), new SpaceProbe("Back", 10, 10, Pale), new SpaceProbe("Front", 10, 10, Red))], canvas);

        Assert.Equal(5, canvas.Pages.Count);
        for (var page = 0; page < 5; page++)
        {
            var calls = canvas.Pages[page].Calls;
            var blocks = calls.Where(call => call.Color == Blue).Select(call => (call.X, call.Y)).ToList();
            var expected = Enumerable.Range(0, page < 4 ? 7 : 2).Select(k => (50.0, 60.0 + (100.0 * k))).ToList();
            Assert.Equal(expected, blocks);
            Assert.Equal(new CanvasCall("Rectangle", 0, 0, Width, Height, Pale), calls[0]);
            Assert.Equal(new CanvasCall("Rectangle", 0, 0, Width, Height, Red), calls[^1]);
        }
    }

    [Theory]
    [InlineData("Background", "background layer")]
    [InlineData("Foreground", "foreground layer")]
    public void ALayerThatDoesntFitNamesIt(string slot, string kind)
    {
        var tall = new FixedBlock("Tall", 595, 900, Black);
        var set = slot == "Background" ? Layered(Blocks(3), background: tall) : Layered(Blocks(3), foreground: tall);

        var error = Assert.Throws<LayoutException>(() => LayoutEngine.Generate([set], new RecordingCanvas()));

        Assert.Equal($"Page 1 > {slot} > Tall", error.ElementPath);
        Assert.Equal((595.0, 842.0), (error.AvailableWidth, error.AvailableHeight));
        Assert.Equal(
            $"Page 1 > {slot} > Tall: the {kind} must fit in full, because it repeats on every page. The space is 595 \u00D7 842 pt, and it needs 595 \u00D7 900 pt.",
            error.Message);
    }

    [Fact]
    public void ALayerIsToldEachPageAsTheFooterIs()
    {
        var layer = new PageProbe("Layer", _ => 10);
        var footer = new PageProbe("Footer", _ => 10);

        LayoutEngine.Generate([new PageSet(Width, Height, Margins, null, Head(), Blocks(10), footer, usesPageInfo: true, foregroundLayer: layer)], new RecordingCanvas());

        Assert.Equal(footer.Shown, layer.Shown);
        Assert.Equal((2, 2, false, true, true), layer.Shown[^1]);
    }

    // A page count only in a layer still runs the passes, so the layer shows the settled count (CO-04).
    [Fact]
    public void APageCountInALayerRunsThePasses()
    {
        var count = new PageCountBlock("Count", _ => 10);

        LayoutEngine.Generate([Layered(Blocks(10), foreground: count)], new RecordingCanvas());

        Assert.Equal([(1, 1, false), (2, 2, false), (1, 2, false), (2, 2, false), (1, 2, true), (2, 2, true)], count.Shown);
    }

    private static PageSet Layered(Element content, Element? background = null, Element? foreground = null, RgbColor? colour = null) =>
        new(Width, Height, Margins, colour, Head(), content, Foot(), backgroundLayer: background, foregroundLayer: foreground);

    private static FixedBlock Head() => new("Head", 495, 10, Grey);

    private static FixedBlock Foot() => new("Foot", 495, 10, Grey);

    private static TestStack Blocks(int count) =>
        new("Stack", Enumerable.Range(1, count).Select(i => new FixedBlock($"Block {i}", 200, 100, Blue)));
}
