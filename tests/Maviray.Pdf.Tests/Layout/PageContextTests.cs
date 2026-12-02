using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Tests.Layout;

// A page with keep-together relaxed (spec TB-08; P2.8 plan, ruling 1) is the same page otherwise.
public sealed class PageContextTests
{
    [Fact]
    public void RelaxedKeepsEverythingElse()
    {
        var sink = new DiagnosticSink(null);
        var page = new PageContext(3, 7, isRenderPass: true, sink);

        var relaxed = page.Relaxed();

        Assert.False(page.KeepTogetherRelaxed);
        Assert.True(relaxed.KeepTogetherRelaxed);
        Assert.Equal((3, 7, true), (relaxed.PageNumber, relaxed.PageCount, relaxed.IsRenderPass));
        Assert.Same(sink, relaxed.Diagnostics);
    }
}
