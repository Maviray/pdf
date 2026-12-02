using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Elements;

// RequireSpace (spec TB-07): None when the space is less than its height and its child doesn't fit fully in it, and
// otherwise its child. Once the child has drawn part of itself, or on a page with keep-together relaxed (TB-08), it is
// its child.
public sealed class RequireSpaceTests
{
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly Size Short = new(495, 150);
    private static readonly PageContext Strict = new(1, 1, isRenderPass: true);
    private static readonly PageContext Relaxed = Strict.Relaxed();

    [Fact]
    public void WithLessThanItsHeightAndAChildThatDoesntFitItIsNone()
    {
        var element = new RequireSpace(200, Lines(30));

        var none = element.Measure(Short, Strict);
        var enough = element.Measure(new Size(495, 250), Strict);

        Assert.Equal((Fit.None, "RequireSpace", Short), (none.Fit, none.Source.Path, none.Space));
        Assert.Equal((Fit.Partial, new Size(100, 250)), (enough.Fit, enough.Size));
    }

    [Fact]
    public void AChildThatFitsInLessIsMeasuredAsItself()
    {
        var measurement = new RequireSpace(200, new FixedBlock("Block", 100, 100, Blue)).Measure(Short, Strict);

        Assert.Equal((Fit.Full, new Size(100, 100)), (measurement.Fit, measurement.Size));
    }

    [Fact]
    public void AHeightOfZeroNeverMovesIt()
    {
        var measurement = new RequireSpace(0, Lines(30)).Measure(new Size(495, 15), Strict);

        Assert.Equal((Fit.Partial, new Size(100, 10)), (measurement.Fit, measurement.Size));
    }

    // 0.1 + 0.2 is a little more than 0.3, and the tolerance of L-03 meets it.
    [Fact]
    public void AHeightThatFillsTheSpaceExactlyIsMet()
    {
        var measurement = new RequireSpace(0.1 + 0.2, new SplittingBlock("Thin", 100, 0.1, 30, Blue)).Measure(new Size(495, 0.3), Strict);

        Assert.Equal(Fit.Partial, measurement.Fit);
    }

    [Fact]
    public void RelaxedItIsItsChild()
    {
        var measurement = new RequireSpace(200, Lines(30)).Measure(Short, Relaxed);

        Assert.Equal((Fit.Partial, new Size(100, 150), "RequireSpace > Lines"), (measurement.Fit, measurement.Size, measurement.Source.Path));
    }

    [Fact]
    public void OnceItsChildHasDrawnPartOfItselfItIsItsChild()
    {
        var element = new RequireSpace(200, Lines(30));
        _ = element.Draw(Short, NullCanvas.Instance, Relaxed);

        var rest = element.Measure(new Size(495, 100), Strict);

        Assert.Equal((Fit.Partial, new Size(100, 100)), (rest.Fit, rest.Size));
    }

    [Fact]
    public void ResetForgetsThatItStarted()
    {
        var element = new RequireSpace(200, Lines(30));
        _ = element.Draw(Short, NullCanvas.Instance, Relaxed);

        element.Reset();

        Assert.Equal(Fit.None, element.Measure(Short, Strict).Fit);
    }

    // 742 - 600 leaves 142: less than 200, and 30 lines don't fit, so they start on page 2. 100 is met, and 14 lines fit.
    [Fact]
    public void InAColumnItStartsOnTheNextPage()
    {
        var moved = Generate(new Column([new FixedBlock("Top", 495, 600, Blue), new RequireSpace(200, Lines(30))], 0));
        var met = Generate(new Column([new FixedBlock("Top", 495, 600, Blue), new RequireSpace(100, Lines(30))], 0));

        Assert.Equal([1, 30], moved.Select(page => page.Count));
        Assert.Equal([1 + 14, 16], met.Select(page => page.Count));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void ABadHeightThrows(double height) =>
        Assert.Equal("height", Assert.Throws<ArgumentOutOfRangeException>(() => new RequireSpace(height, Lines(1))).ParamName);

    [Fact]
    public void ItSatisfiesTheElementContract()
    {
        Size[] sizes = [new(495, 742), new(200, 95), new(495, 15)];

        ElementContract.Check(() => new RequireSpace(200, Lines(30)), Strict, sizes);
        ElementContract.Check(() => new RequireSpace(200, Lines(30)), Relaxed, sizes);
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
