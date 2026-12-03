using Maviray.Pdf.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Layout;

// A page relaxes keep-together for the elements it names, or for every one (spec TB-08 and TB-12; P2.8 plan, ruling 1;
// P2.10 plan, ruling 1). It is the same page otherwise.
public sealed class PageContextTests
{
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly PageContext Page = new(3, 7, isRenderPass: true);
    private readonly FixedBlock _a = new("A", 10, 10, Blue);
    private readonly FixedBlock _b = new("B", 10, 10, Blue);

    [Fact]
    public void RelaxedForOneElementRelaxesOnlyIt()
    {
        var relaxed = Page.Relaxed(_a);

        Assert.Equal((false, false), (Page.Relaxes(_a), Page.Relaxes(_b)));
        Assert.Equal((true, false), (relaxed.Relaxes(_a), relaxed.Relaxes(_b)));
    }

    [Fact]
    public void RelaxingAddsUp()
    {
        var relaxed = Page.Relaxed(_a).Relaxed(_b);

        Assert.Equal((true, true), (relaxed.Relaxes(_a), relaxed.Relaxes(_b)));
    }

    [Fact]
    public void RelaxedRelaxesEveryElement()
    {
        Assert.Equal((true, true), (Page.Relaxed().Relaxes(_a), Page.Relaxed().Relaxes(_b)));
        Assert.True(Page.Relaxed().Relaxed(_a).Relaxes(_b));
    }

    [Fact]
    public void RelaxedKeepsEverythingElse()
    {
        var sink = new DiagnosticSink(null);
        var page = new PageContext(3, 7, isRenderPass: true, sink);

        foreach (var relaxed in new[] { page.Relaxed(), page.Relaxed(_a) })
        {
            Assert.Equal((3, 7, true), (relaxed.PageNumber, relaxed.PageCount, relaxed.IsRenderPass));
            Assert.Same(sink, relaxed.Diagnostics);
        }
    }

    // Whether a page is the first or last of its set (spec CO-04) belongs to the page too.
    [Fact]
    public void RelaxedKeepsFirstAndLast()
    {
        var page = new PageContext(3, 7, isRenderPass: true, isFirst: true, isLast: true);

        Assert.Equal((true, true), (page.Relaxed().IsFirst, page.Relaxed().IsLast));
        Assert.Equal((true, true), (page.Relaxed(_a).IsFirst, page.Relaxed(_a).IsLast));
    }

    [Fact]
    public void InfoGivesTheContextsValues()
    {
        var info = new PageContext(3, 7, isRenderPass: false, isFirst: true, isLast: false).Info;

        Assert.Equal((3, 7, true, false), (info.Number, info.Count, info.IsFirst, info.IsLast));
    }
}
