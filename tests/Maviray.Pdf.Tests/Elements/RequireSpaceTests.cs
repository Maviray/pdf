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

    // 209 pt meet the 205 it requires, and 20 lines fit. Reporting their 200 would make it None at its own measured
    // size (L-03), so a child that splits short of the height still takes it, as MinHeight does (P2.8 review).
    [Fact]
    public void AChildThatSplitsShortOfItsHeightStillTakesIt()
    {
        var element = new RequireSpace(205, Lines(30));

        var strict = element.Measure(new Size(495, 209), Strict);
        var relaxed = element.Measure(new Size(495, 209), Relaxed);
        var atSize = element.Measure(strict.Size, Strict);

        Assert.Equal((Fit.Partial, new Size(100, 205)), (strict.Fit, strict.Size));
        Assert.Equal((Fit.Partial, new Size(100, 205)), (relaxed.Fit, relaxed.Size));
        Assert.Equal((Fit.Partial, new Size(100, 205)), (atSize.Fit, atSize.Size));
    }

    // A height a little over the space is met within the tolerance of L-03, and the size it takes stays within the space.
    [Fact]
    public void TheHeightItTakesStaysWithinTheSpace()
    {
        var measurement = new RequireSpace(100.0000005, Lines(30)).Measure(new Size(495, 100), Strict);

        Assert.Equal((Fit.Partial, new Size(100, 100)), (measurement.Fit, measurement.Size));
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
        var element = new RequireSpace(200, Lines(30));

        foreach (var page in new[] { Relaxed, Strict.Relaxed(element) })
        {
            var measurement = element.Measure(Short, page);
            Assert.Equal((Fit.Partial, new Size(100, 150), "RequireSpace > Lines"), (measurement.Fit, measurement.Size, measurement.Source.Path));
        }
    }

    // A page relaxes the RequireSpace it names, and no other (TB-12).
    [Fact]
    public void RelaxedForAnotherElementItStillKeepsTogether()
    {
        var measurement = new RequireSpace(200, Lines(30)).Measure(Short, Strict.Relaxed(Lines(1)));

        Assert.Equal((Fit.None, "RequireSpace"), (measurement.Fit, measurement.Source.Path));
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

    // 108 pt are left on page 1: 105 are met, and 10 lines fit. A Row and a table row draw their items at the height
    // they measured, so the lines must fit there too (P2.8 review). The table's header repeats, so each of its pages
    // has room for 10 lines.
    [Fact]
    public void InARowOrATableCellItDrawsWhatItMeasured()
    {
        var row = new Row(
            [new RowItem(RowItemKind.Flex, 1, new RequireSpace(105, Lines(30))), new RowItem(RowItemKind.Flex, 1, new FixedBlock("Side", 10, 50, Blue))],
            0);
        var table = new Table(
            [new TableColumn(RowItemKind.Fixed, 100)],
            [new TableCell(new FixedBlock("Head", 10, 634, Blue))],
            [new TableCell(new RequireSpace(105, Lines(30)))],
            []);

        var inRow = Generate(new Column([new FixedBlock("Top", 495, 634, Blue), row], 0));
        var inTable = Generate(table);

        Assert.Equal([1 + 10 + 1, 20], inRow.Select(page => page.Count));
        Assert.Equal([1 + 10, 1 + 10, 1 + 10], inTable.Select(page => page.Count));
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
        Size[] sizes = [new(495, 742), new(200, 95), new(495, 15), new(495, 209)];

        ElementContract.Check(() => new RequireSpace(205, Lines(30)), Strict, sizes);
        ElementContract.Check(() => new RequireSpace(205, Lines(30)), Relaxed, sizes);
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
