using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Elements;

// KeepTogether (spec TB-07): as its child, except that a split is None, so the child moves to the next page whole. Once
// the child has drawn part of itself, or on a page with keep-together relaxed (TB-08), it is its child.
public sealed class KeepTogetherTests
{
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly Size Space = new(495, 742);
    private static readonly PageContext Strict = new(1, 1, isRenderPass: true);
    private static readonly PageContext Relaxed = Strict.Relaxed();

    [Fact]
    public void AChildThatFitsIsMeasuredAsItself()
    {
        var measurement = new KeepTogether(new FixedBlock("Block", 100, 300, Blue)).Measure(Space, Strict);

        Assert.Equal((Fit.Full, new Size(100, 300)), (measurement.Fit, measurement.Size));
    }

    [Fact]
    public void AChildThatWouldSplitIsNone()
    {
        var measurement = new KeepTogether(Lines(100)).Measure(Space, Strict);

        Assert.Equal((Fit.None, "KeepTogether", Space), (measurement.Fit, measurement.Source.Path, measurement.Space));
    }

    [Fact]
    public void RelaxedItIsItsChild()
    {
        var element = new KeepTogether(Lines(100));

        foreach (var page in new[] { Relaxed, Strict.Relaxed(element) })
        {
            var measurement = element.Measure(Space, page);
            Assert.Equal((Fit.Partial, new Size(100, 740), "KeepTogether > Lines"), (measurement.Fit, measurement.Size, measurement.Source.Path));
        }
    }

    // A page relaxes the KeepTogether it names, and no other (TB-12).
    [Fact]
    public void RelaxedForAnotherElementItStillKeepsTogether()
    {
        var measurement = new KeepTogether(Lines(100)).Measure(Space, Strict.Relaxed(Lines(1)));

        Assert.Equal((Fit.None, "KeepTogether"), (measurement.Fit, measurement.Source.Path));
    }

    [Fact]
    public void OnceItsChildHasDrawnPartOfItselfItIsItsChild()
    {
        var shorter = new KeepTogether(Lines(100));
        var longer = new KeepTogether(Lines(200));
        _ = shorter.Draw(Space, NullCanvas.Instance, Relaxed);
        _ = longer.Draw(Space, NullCanvas.Instance, Relaxed);

        var rest = shorter.Measure(Space, Strict);

        Assert.Equal((Fit.Full, new Size(100, 260)), (rest.Fit, rest.Size));
        Assert.Equal(Fit.Partial, longer.Measure(Space, Strict).Fit);
    }

    [Fact]
    public void ResetForgetsThatItStarted()
    {
        var element = new KeepTogether(Lines(100));
        _ = element.Draw(Space, NullCanvas.Instance, Relaxed);

        element.Reset();

        Assert.Equal(Fit.None, element.Measure(Space, Strict).Fit);
    }

    [Fact]
    public void InAColumnItMovesToTheNextPageWhole()
    {
        var pages = Generate(new Column([new FixedBlock("Top", 495, 500, Blue), new KeepTogether(Lines(30))], 0));

        Assert.Equal(2, pages.Count);
        Assert.Single(pages[0]);
        Assert.Equal(30, pages[1].Count);
        Assert.Equal(50, pages[1][0].Y);
    }

    [Fact]
    public void AroundATableItMovesTheWholeTable()
    {
        var rows = Enumerable.Range(0, 10).Select(_ => new TableCell(new SpaceProbe("Probe", 10, 20, Blue)));
        var table = Tables.Of([new TableColumn(RowItemKind.Fixed, 100)], rows);

        var pages = Generate(new Column([new FixedBlock("Top", 495, 600, Blue), new KeepTogether(table)], 0));

        Assert.Equal(2, pages.Count);
        Assert.Single(pages[0]);
        Assert.Equal(Enumerable.Range(0, 10).Select(row => 50.0 + (20 * row)), pages[1].Select(call => call.Y));
    }

    [Fact]
    public void ItSatisfiesTheElementContract()
    {
        Size[] sizes = [Space, new(200, 95), new(495, 15)];

        ElementContract.Check(() => new KeepTogether(Lines(30)), Strict, sizes);
        ElementContract.Check(() => new KeepTogether(Lines(30)), Relaxed, sizes);
    }

    /// <summary>Each page's calls, with <paramref name="content"/> on pages of 595 × 842 with margins of 50.</summary>
    private static List<List<CanvasCall>> Generate(Element content)
    {
        var canvas = new RecordingCanvas();
        LayoutEngine.Generate([new PageSet(595, 842, new Margins(50, 50, 50, 50), null, null, content, null)], canvas);
        return [.. canvas.Pages.Select(page => page.Calls)];
    }

    private static SplittingBlock Lines(int lines) => new("Lines", 100, 10, lines, Blue);
}
