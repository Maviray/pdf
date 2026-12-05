using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Elements;

// A page component (spec CO-03): composed for each page it stands on, once per page however often it is measured, and
// kept on one page.
public sealed class PageComponentTests
{
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly Size Space = new(495, 742);
    private static readonly PageContext Page1 = new(1, 1, isRenderPass: false, isFirst: true);
    private static readonly PageContext Page2 = new(2, 2, isRenderPass: false);

    // Page 1 with a tally of n, in fresh dictionaries each time, so only the values can match.
    private static PageContext OnPage1(decimal n) =>
        new(1, 1, isRenderPass: false, isFirst: true, tallies: new PageTallies(new Dictionary<string, decimal> { ["n"] = n }, new Dictionary<string, decimal>()));

    [Fact]
    public void ItIsComposedOncePerPageHoweverOftenMeasured()
    {
        var composed = new List<int>();
        var element = new PageComponent(info =>
        {
            composed.Add(info.Number);
            return new FixedBlock("Block", 100, 50, Blue);
        });

        _ = element.Measure(Space, Page1);
        _ = element.Measure(Space, Page1.Relaxed());
        _ = element.Measure(new Size(495, 100), Page1);
        _ = element.Measure(Space, Page2);

        Assert.Equal([1, 2], composed);
    }

    [Fact]
    public void AChildThatWouldSplitIsNone()
    {
        var measurement = new PageComponent(_ => new SplittingBlock("Lines", 100, 20, 100, Blue)).Measure(Space, Page1);

        Assert.Equal((Fit.None, "Component"), (measurement.Fit, measurement.Source.Path));
    }

    [Fact]
    public void AChildTooTallForAnEmptyPageThrowsWithItsPath()
    {
        var content = new PageComponent(_ => new FixedBlock("Tall", 100, 900, Blue));

        var error = Assert.Throws<LayoutException>(() => LayoutEngine.Generate(
            [new PageSet(595, 842, new Margins(50, 50, 50, 50), null, null, content, null, usesPageInfo: true)],
            new RecordingCanvas()));

        Assert.StartsWith("Page 1 > Content > Component > Tall", error.ElementPath, StringComparison.Ordinal);
    }

    // A component keeps no state, so the same values compose the same content: after Reset it is reused, from its start.
    [Fact]
    public void AfterResetTheSameValuesReuseTheCompositionFromItsStart()
    {
        var composed = 0;
        var element = new PageComponent(_ =>
        {
            composed++;
            return new SplittingBlock("Lines", 100, 20, 30, Blue);
        });
        _ = element.Measure(Space, Page1);
        _ = element.Draw(Space, NullCanvas.Instance, Page1);

        element.Reset();
        var again = element.Measure(Space, Page1);

        Assert.Equal((1, Fit.Full, new Size(100, 600)), (composed, again.Fit, again.Size));
    }

    [Fact]
    public void AfterResetOtherValuesComposeAgain()
    {
        var composed = new List<int>();
        var element = new PageComponent(info =>
        {
            composed.Add(info.Count);
            return new FixedBlock("Block", 100, 50, Blue);
        });
        _ = element.Measure(Space, Page1);

        element.Reset();
        _ = element.Measure(Space, new PageContext(1, 3, isRenderPass: false, isFirst: true));

        Assert.Equal([1, 3], composed);
    }

    // The tallies are values a page tells a component too (P2.15 log; P2.16 plan, ruling 6).
    [Fact]
    public void OnlyOtherTalliesComposeAgain()
    {
        var composed = 0;
        var element = new PageComponent(_ =>
        {
            composed++;
            return new FixedBlock("Block", 100, 50, Blue);
        });
        _ = element.Measure(Space, OnPage1(3m));

        element.Reset();
        _ = element.Measure(Space, OnPage1(3m));
        Assert.Equal(1, composed);

        element.Reset();
        _ = element.Measure(Space, OnPage1(4m));
        Assert.Equal(2, composed);
    }

    [Fact]
    public void ItSatisfiesTheElementContract()
    {
        Size[] sizes = [Space, new(200, 95), new(495, 15)];

        ElementContract.Check(() => new PageComponent(_ => new FixedBlock("Block", 100, 50, Blue)), Page1, sizes);
        ElementContract.Check(() => new PageComponent(_ => new SplittingBlock("Lines", 100, 20, 30, Blue)), Page1, sizes);
    }
}
