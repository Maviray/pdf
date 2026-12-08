using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Tests.Layout;

// When two passes ended alike (spec CO-04, PN-02; P3.9 plan, ruling 6).
public sealed class PassEndTests
{
    // Where a run ends sets what PageCount shows, so with a restart the sets' last pages count even without page
    // information.
    [Fact]
    public void TheSetsLastPagesCountWhenTheNumberingRestarts()
    {
        var before = End(1, 3);
        var after = End(2, 3);

        Assert.False(after.Matches(before, usesPageInfo: false, restarts: true, tracksPlaces: false));
        Assert.True(after.Matches(before, usesPageInfo: false, restarts: false, tracksPlaces: false));
    }

    private static PassEnd End(params int[] setEnds) =>
        new(3, setEnds, [.. Enumerable.Range(0, 3).Select(_ => new Dictionary<string, decimal>(StringComparer.Ordinal))], new NavigationRecorder());
}
