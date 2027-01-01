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
    public void RelaxedKeepsTheTalliesAndTheRecorder()
    {
        var tallies = new PageTallies(new Dictionary<string, decimal> { ["n"] = 3m }, new Dictionary<string, decimal> { ["n"] = 5m });
        var recorder = new TallyRecorder();
        var page = new PageContext(2, 3, isRenderPass: false, tallies: tallies, recorder: recorder);

        Assert.Same(recorder, page.Relaxed().Recorder);
        Assert.Same(tallies, page.Relaxed(_a).Tallies);
        Assert.Equal((3m, 5m), (page.Relaxed().Info.Tally("n"), page.Relaxed(_a).Info.TallyBefore("n")));
    }

    [Fact]
    public void AnUnknownTallyIsZeroAndANullKeyThrows()
    {
        var info = new PageContext(1, 1, isRenderPass: false).Info;

        Assert.Equal((0m, 0m), (info.Tally("n"), info.TallyBefore("n")));
        Assert.Throws<ArgumentNullException>(() => info.Tally(null!));
        Assert.Throws<ArgumentNullException>(() => info.TallyBefore(null!));
    }

    [Fact]
    public void InfoGivesTheContextsValues()
    {
        var info = new PageContext(3, 7, isRenderPass: false, isFirst: true, isLast: false).Info;

        Assert.Equal((3, 7, true, false), (info.Number, info.Count, info.IsFirst, info.IsLast));
    }

    // An element in a line that doesn't fit in its own size is drawn on a page whose content keeps its heights (#285).
    [Fact]
    public void APageKeepsOwnHeightsOnceItIsToldTo()
    {
        var sink = new DiagnosticSink(null);
        var tallies = new PageTallies(new Dictionary<string, decimal> { ["n"] = 3m }, new Dictionary<string, decimal> { ["n"] = 5m });
        var (recorder, navigation, known) = (new TallyRecorder(), new NavigationRecorder(), new NavigationRecorder());
        var label = new PageLabel(4, NumberFormat.LowerRoman);
        var page = new PageContext(3, 7, isRenderPass: true, sink, isFirst: true, isLast: true, tallies, recorder, navigation, known, label)
            .Relaxed(_a);

        var keeping = page.KeepingOwnHeights();

        Assert.Equal((false, false, false), (page.KeepsOwnHeights, page.Relaxed().KeepsOwnHeights, page.Quiet().KeepsOwnHeights));
        Assert.Equal(
            (true, true, true, true),
            (keeping.KeepsOwnHeights, keeping.Relaxed().KeepsOwnHeights, keeping.Relaxed(_b).KeepsOwnHeights,
                keeping.Quiet().KeepsOwnHeights));
        Assert.Equal(
            (3, 7, true, true, true),
            (keeping.PageNumber, keeping.PageCount, keeping.IsRenderPass, keeping.IsFirst, keeping.IsLast));
        Assert.Equal((true, false), (keeping.Relaxes(_a), keeping.Relaxes(_b)));
        Assert.True(page.Relaxed().KeepingOwnHeights().Relaxes(_b));
        Assert.Same(sink, keeping.Diagnostics);
        Assert.Same(tallies, keeping.Tallies);
        Assert.Same(recorder, keeping.Recorder);
        Assert.Same(navigation, keeping.Navigation);
        Assert.Same(known, keeping.Known);
        Assert.Equal(label, keeping.Label);
    }

    // Columns draw their child again to measure it, through a page that records nothing: no diagnostics, tallies or
    // navigation, and otherwise the same page, so the child lays out as it does there (P3.21 plan, ruling 6).
    [Fact]
    public void AQuietPageKeepsItsValuesAndRecordsNothing()
    {
        var tallies = new PageTallies(new Dictionary<string, decimal> { ["n"] = 3m }, new Dictionary<string, decimal> { ["n"] = 5m });
        var known = new NavigationRecorder();
        var label = new PageLabel(4, NumberFormat.LowerRoman);
        var page = new PageContext(3, 7, isRenderPass: true, new DiagnosticSink(null), isFirst: true, isLast: true, tallies, new TallyRecorder(), new NavigationRecorder(), known, label).Relaxed(_a);

        var quiet = page.Quiet();

        Assert.Equal((3, 7, true, true, true), (quiet.PageNumber, quiet.PageCount, quiet.IsRenderPass, quiet.IsFirst, quiet.IsLast));
        Assert.Same(tallies, quiet.Tallies);
        Assert.Same(known, quiet.Known);
        Assert.Equal(label, quiet.Label);
        Assert.Equal((true, false), (quiet.Relaxes(_a), quiet.Relaxes(_b)));
        Assert.Equal((4, 7), (quiet.Info.Number, quiet.Info.Count));
        Assert.Null(quiet.Diagnostics);
        Assert.Null(quiet.Recorder);
        Assert.Null(quiet.Navigation);
        Assert.True(page.Relaxed().Quiet().Relaxes(_b));
    }
}
