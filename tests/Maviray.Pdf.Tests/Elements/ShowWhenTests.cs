using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Elements;

// ShowWhen (spec CO-05): as its child where its condition holds, and nothing where it doesn't. In the flow of the content
// it is asked where the child would start, and once the child has drawn a part, it runs to its end.
public sealed class ShowWhenTests
{
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly RgbColor Red = new(1, 0, 0);
    private static readonly Size Space = new(495, 742);
    private static readonly PageContext Page = new(1, 1, isRenderPass: true, isFirst: true);

    [Fact]
    public void AFalseConditionTakesNoSpaceAndDrawsNothing()
    {
        var element = new ShowWhen(new FixedBlock("Block", 100, 300, Red), _ => false);

        var measurement = element.Measure(Space, Page);

        Assert.Equal((Fit.Full, new Size(0, 0)), (measurement.Fit, measurement.Size));
        Assert.DoesNotContain(Generate(element).SelectMany(page => page), call => call.Color == Red);
    }

    [Fact]
    public void ATrueConditionIsItsChild()
    {
        var measurement = new ShowWhen(new FixedBlock("Block", 100, 300, Red), _ => true).Measure(Space, Page);

        Assert.Equal((Fit.Full, new Size(100, 300), "ShowWhen > Block"), (measurement.Fit, measurement.Size, measurement.Source.Path));
    }

    [Fact]
    public void FalseWhereTheFlowReachesItLeavesItOutForGood()
    {
        var content = new TestStack("Stack", [new ShowWhen(new FixedBlock("Block", 100, 50, Red), page => page.Number >= 2), Lines(60)]);

        var pages = Generate(content);

        Assert.Equal(2, pages.Count);
        Assert.DoesNotContain(pages.SelectMany(page => page), call => call.Color == Red);
    }

    [Fact]
    public void TrueWithNoRoomIsAskedAgainOnTheNextPage()
    {
        var content = new TestStack("Stack", [new FixedBlock("Filler", 100, 700, Blue), new ShowWhen(new FixedBlock("Block", 100, 100, Red), page => page.Number == 1)]);

        var pages = Generate(content);

        Assert.DoesNotContain(pages.SelectMany(page => page), call => call.Color == Red);
    }

    [Fact]
    public void AStartedChildRunsToItsEnd()
    {
        var pages = Generate(new ShowWhen(Lines(60), page => page.Number == 1));

        Assert.Equal([37, 23], pages.Select(page => page.Count));
    }

    [Fact]
    public void ResetAsksAgain()
    {
        var show = false;
        var element = new ShowWhen(new FixedBlock("Block", 100, 300, Red), _ => show);
        _ = element.Draw(Space, NullCanvas.Instance, Page);
        show = true;

        Assert.Equal(new Size(0, 0), element.Measure(Space, Page).Size);
        element.Reset();
        Assert.Equal(new Size(100, 300), element.Measure(Space, Page).Size);
    }

    [Fact]
    public void AnErrorInsideNamesIt()
    {
        var error = Assert.Throws<LayoutException>(() => Generate(new ShowWhen(new FixedBlock("Tall", 100, 900, Red), _ => true)));

        Assert.StartsWith("Page 1 > Content > ShowWhen > Tall", error.ElementPath, StringComparison.Ordinal);
    }

    [Fact]
    public void ItSatisfiesTheElementContract()
    {
        Size[] sizes = [Space, new(200, 95), new(495, 15)];

        ElementContract.Check(() => new ShowWhen(Lines(30), _ => true), Page, sizes);
        ElementContract.Check(() => new ShowWhen(Lines(30), _ => false), Page, sizes);
    }

    private static SplittingBlock Lines(int count) => new("Lines", 100, 20, count, Blue);

    /// <summary>Each page's calls, with <paramref name="content"/> on pages of 595 × 842 with margins of 50.</summary>
    private static List<List<CanvasCall>> Generate(Element content)
    {
        var canvas = new RecordingCanvas();
        LayoutEngine.Generate([new PageSet(595, 842, new Margins(50, 50, 50, 50), null, null, content, null, usesPageInfo: true)], canvas);
        return [.. canvas.Pages.Select(page => page.Calls)];
    }
}
