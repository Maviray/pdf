using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Elements;

// Layers (spec CO-07): the main layer drives size and paging, and every other layer is laid out in the space Layers is
// drawn in, on each page the main layer draws a part of, in the order of the calls. Pages are 595 × 842 with margins of
// 50, so the content area is 495 × 742.
public sealed class LayersTests
{
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly RgbColor Red = new(1, 0, 0);
    private static readonly RgbColor Green = new(0, 1, 0);
    private static readonly RgbColor Grey = new(0.5, 0.5, 0.5);
    private static readonly Size Space = new(495, 742);
    private static readonly PageContext Page = new(1, 1, isRenderPass: true, isFirst: true);

    [Fact]
    public void TheMainLayersMeasurementIsReturned()
    {
        var measurement = new Layers([new FixedBlock("Mark", 50, 50, Red), Lines(100)], 1).Measure(Space, Page);

        Assert.Equal((Fit.Partial, new Size(100, 740), "Layers > Main > Lines"), (measurement.Fit, measurement.Size, measurement.Source.Path));
    }

    [Fact]
    public void TheLayersDrawInTheOrderOfTheCalls()
    {
        var pages = Generate(new Layers([new FixedBlock("Below", 50, 50, Red), new FixedBlock("Middle", 50, 50, Green), new FixedBlock("Above", 50, 50, Grey)], 1));

        Assert.Equal([Red, Green, Grey], pages[0].Select(call => call.Color));
    }

    // The content slot draws its child in the whole content area on every page, the last included (CO-07).
    [Fact]
    public void AsTheContentItGivesTheOtherLayersTheWholeAreaOnEveryPage()
    {
        var pages = Generate(new Layers([Lines(60), new SpaceProbe("Mark", 10, 10, Red)], 0));

        Assert.Equal([(495d, 742d), (495d, 742d)], pages.Select(page => page.Single(call => call.Color == Red)).Select(mark => (mark.Width, mark.Height)));
    }

    // A Column draws an item at its measured height, which is the main layer's: 37 lines, then 23.
    [Fact]
    public void InAColumnItGivesTheOtherLayersTheMainLayersHeight()
    {
        var pages = Generate(new Column([new Layers([Lines(60), new SpaceProbe("Mark", 10, 10, Red)], 0)], 0));

        Assert.Equal([(495d, 740d), (495d, 460d)], pages.Select(page => page.Single(call => call.Color == Red)).Select(mark => (mark.Width, mark.Height)));
    }

    // Another layer is reset after each page, as a header is, so one with state draws in full again on the next page.
    [Fact]
    public void AnotherLayerDrawsAgainOnEveryPage()
    {
        var pages = Generate(new Layers([Lines(60), new SplittingBlock("Mark", 50, 20, 2, Red)], 0));

        Assert.Equal([2, 2], pages.Select(page => page.Count(call => call.Color == Red)));
    }

    [Fact]
    public void ALayerThatDoesntFitThrowsWithItsPath()
    {
        var content = new Layers([new FixedBlock("Tall", 100, 900, Red), new FixedBlock("Short", 100, 50, Blue)], 1);

        var error = Assert.Throws<LayoutException>(() => Generate(content));

        Assert.StartsWith("Page 1 > Content > Layers > Layer 1", error.ElementPath, StringComparison.Ordinal);
    }

    // The main layer, kept together, doesn't fit below the block, so it moves to page 2, and its other layer with it.
    [Fact]
    public void ItDrawsTheOtherLayersOnlyWhereTheMainLayerDrawsAPart()
    {
        var content = new Column([new FixedBlock("Top", 495, 400, Grey), new Layers([new KeepTogether(Lines(30)), new FixedBlock("Mark", 10, 10, Red)], 0)], 0);

        var pages = Generate(content);

        Assert.Equal([0, 1], pages.Select(page => page.Count(call => call.Color == Red)));
    }

    // On page 2 the main layer is only the page break's second part, which a Column draws with no height, so there is no
    // part to lay the other layers over (P2.17 review).
    [Fact]
    public void ItDrawsNoOtherLayerInASpaceWithNoHeight()
    {
        var content = new Column([new Layers([new Column([Lines(10), new PageBreak()], 0), new FixedBlock("Mark", 10, 10, Red)], 0)], 0);

        var pages = Generate(content);

        Assert.Equal([1, 0], pages.Select(page => page.Count(call => call.Color == Red)));
    }

    [Fact]
    public void ItSatisfiesTheElementContract() =>
        ElementContract.Check(() => new Layers([Lines(30), new FixedBlock("Mark", 10, 10, Red)], 0), Page, [Space, new(200, 95), new(495, 15)]);

    private static SplittingBlock Lines(int count) => new("Lines", 100, 20, count, Blue);

    /// <summary>Each page's calls, with <paramref name="content"/> on pages of 595 × 842 with margins of 50.</summary>
    private static List<List<CanvasCall>> Generate(Element content)
    {
        var canvas = new RecordingCanvas();
        LayoutEngine.Generate([new PageSet(595, 842, new Margins(50, 50, 50, 50), null, null, content, null)], canvas);
        return [.. canvas.Pages.Select(page => page.Calls)];
    }
}
