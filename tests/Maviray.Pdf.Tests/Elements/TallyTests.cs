using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Elements;

// Tally (spec CO-06): its amount counts on the page where its content is drawn in full, once, and it adds no name to
// paths. A footer probe reads each page's tally in the render pass.
public sealed class TallyTests
{
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly Size Space = new(495, 742);

    [Fact]
    public void ASplitChildAddsOnItsLastPageOnly()
    {
        var probe = Probe();

        Generate(new Tally(Lines(60), "n", 5m), probe);

        Assert.Equal([0m, 5m], Rendered(probe));
    }

    [Fact]
    public void AConditionAroundItHidesItsAmount()
    {
        var probe = Probe();

        Generate(new ShowWhen(new Tally(new FixedBlock("Block", 100, 50, Blue), "n", 5m), _ => false), probe);

        Assert.Equal([0m], Rendered(probe));
    }

    [Fact]
    public void AConditionDirectlyInsideItHidesItsAmount()
    {
        var probe = Probe();

        Generate(new Tally(new ShowWhen(new FixedBlock("Block", 100, 50, Blue), _ => false), "n", 5m), probe);

        Assert.Equal([0m], Rendered(probe));
    }

    [Fact]
    public void InAHeaderItAddsOnEveryPage()
    {
        var probe = Probe();

        Generate(Lines(60), probe, header: new Tally(new FixedBlock("Head", 100, 10, Blue), "n", 1m));

        Assert.Equal([1m, 1m], Rendered(probe));
    }

    // TB-12 relaxes the KeepTogether on page 1, where the relax loop measures it again: the amount still counts once.
    [Fact]
    public void InsideARelaxedKeepTogetherItAddsOnce()
    {
        var probe = Probe();

        Generate(new KeepTogether(new Tally(Lines(60), "n", 5m)), probe);

        Assert.Equal([0m, 5m], Rendered(probe));
    }

    [Fact]
    public void ItsChildsPathHoldsNoTally()
    {
        var error = Assert.Throws<LayoutException>(() => Generate(new Tally(new FixedBlock("Block", 100, 900, Blue), "n", 1m), Probe()));

        Assert.StartsWith("Page 1 > Content > Block", error.ElementPath, StringComparison.Ordinal);
    }

    [Fact]
    public void AnOverflowOnOnePageIsNamed()
    {
        var content = new TestStack("Stack", [new Tally(new FixedBlock("A", 100, 50, Blue), "n", decimal.MaxValue), new Tally(new FixedBlock("B", 100, 50, Blue), "n", decimal.MaxValue)]);

        var error = Assert.Throws<LayoutException>(() => Generate(content, Probe()));

        Assert.Equal("Page 1 > Content > Stack > B: the tally 'n' overflows a decimal on this page.", error.Message);
    }

    [Fact]
    public void ItSatisfiesTheElementContract() =>
        ElementContract.Check(() => new Tally(Lines(30), "n", 1m), new PageContext(1, 1, isRenderPass: true), [Space, new(200, 95), new(495, 15)]);

    private static SplittingBlock Lines(int count) => new("Lines", 100, 20, count, Blue);

    private static TallyProbe Probe() => new("Probe", "n", _ => 10);

    private static decimal[] Rendered(TallyProbe probe) => [.. probe.Shown.Where(shown => shown.Render).Select(shown => shown.Tally)];

    /// <summary>
    /// <paramref name="content"/> on pages of 595 × 842 with margins of 50, with <paramref name="probe"/> as the footer, in
    /// a set that uses page information.
    /// </summary>
    private static void Generate(Element content, TallyProbe probe, Element? header = null) =>
        LayoutEngine.Generate([new PageSet(595, 842, new Margins(50, 50, 50, 50), null, header, content, probe, usesPageInfo: true)], new RecordingCanvas());
}
