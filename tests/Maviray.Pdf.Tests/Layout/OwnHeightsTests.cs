using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Layout;

// An element set in a line is drawn in the size it measured in an unbounded height (IE-01). Where it doesn't fit there,
// its content keeps the heights it was measured with (#285).
public sealed class OwnHeightsTests
{
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly PageContext Page = new(1, 1, isRenderPass: true);
    private static readonly PageContext Keeping = Page.KeepingOwnHeights();

    // The image, 48 x 32, is stretched over the height it is given, and then the block of 30 has no room.
    [Theory]
    [InlineData(62, double.PositiveInfinity)]
    [InlineData(90, double.PositiveInfinity)]
    [InlineData(61, 61)]
    public void TheSpaceIsUnboundedWhereTheElementFitsAtItsOwnHeightOnly(double height, double expected)
    {
        static Element[] Items() => [Stretched(), new FixedBlock("Block", 48, 30, Blue)];

        Assert.Equal(new Size(48, expected), Space(Items(), new Size(48, height), Keeping));
        Assert.Equal(new Size(48, height), Space(Items(), new Size(48, height), Page));
    }

    [Fact]
    public void TheSpaceStaysWhereTheElementFitsInIt() =>
        Assert.Equal(new Size(48, 62), Space([Stretched()], new Size(48, 62), Keeping));

    [Fact]
    public void AnElementThatThrowsInAnUnboundedHeightGetsTheSpace()
    {
        var wide = new Row([new RowItem(RowItemKind.Fixed, 80, new FixedBlock("Block", 50, 30, Blue))], 0);

        Assert.Equal(new Size(60, 40), Space([wide], new Size(60, 40), Keeping));
    }

    [Fact]
    public void AnUnboundedSpaceStaysAndMeasuresNothing()
    {
        var probe = new MeasureProbe("Probe", 50, 30);
        var unbounded = new Size(60, double.PositiveInfinity);

        Assert.Equal(unbounded, Space([probe], unbounded, Keeping));
        Assert.Empty(probe.Spaces);
    }

    [Fact]
    public void AnElementThatFitsInItsSizeIsDrawnOnItsPage()
    {
        var probe = new ContextProbe("Probe", 50, 30);

        InlineSizing.Draw(probe, new Size(50, 30), NullCanvas.Instance, Page);

        var (page, size) = Assert.Single(probe.Draws);
        Assert.Same(Page, page);
        Assert.Equal(new Size(50, 30), size);
    }

    // The image, 48 x 32, is stretched over the whole height of 62 in the column, and leaves the probe nothing.
    [Fact]
    public void AnElementThatDoesntFitInItsSizeKeepsItsOwnHeights()
    {
        var probe = new ContextProbe("Probe", 48, 30);
        var column = new Column([Stretched(), probe], 0);

        InlineSizing.Draw(column, new Size(48, 62), NullCanvas.Instance, Page);

        var (page, size) = Assert.Single(probe.Draws);
        Assert.True(page.KeepsOwnHeights);
        Assert.Equal(new Size(48, 30), size);
    }

    [Fact]
    public void AnElementThatFitsInNoSizeThrows()
    {
        var error = Assert.Throws<LayoutException>(() => InlineSizing.Draw(new PickyBlock("Picky", 50, 30), new Size(50, 30), NullCanvas.Instance, Page));

        Assert.Equal(
            "Page 1 > Picky: an element in a line is drawn in the size that it measured, and it doesn't fit there. The space is 50 \u00D7 30 pt, and it needs 50 \u00D7 31 pt."
            + " Give each image and each AspectRatio in it a width.",
            error.Message);
    }

    [Fact]
    public void TheErrorGivesTheReasonThatTheElementKnows()
    {
        var turned = new QuarterTurn(left: true, new SplittingBlock("Lines", 40, 12, 30, Blue));

        var error = Assert.Throws<LayoutException>(() => InlineSizing.Draw(turned, new Size(100, 40), NullCanvas.Instance, Page));

        Assert.Equal("Page 1 > TurnLeft: " + QuarterTurn.KeptOnOnePage, error.Message);
    }

    [Fact]
    public void AnElementWithoutAHeightHasNothingToLose()
    {
        var drawn = Record.Exception(() => InlineSizing.Draw(new PickyBlock("Picky", 50, 0), new Size(50, 0), NullCanvas.Instance, Page));

        Assert.Null(drawn);
    }

    private static ImageElement Stretched() => new(RasterImage.Read(TestImages.Bytes("rgb.jpg")), ImageFit.Stretch);

    /// <summary>The space for a column of <paramref name="items"/>, each measured in what is left of it.</summary>
    private static Size Space(Element[] items, Size available, PageContext page) =>
        OwnHeights.Space(new Column(items, 0), available, page, (_, space, on) => Stack(items, space, on));

    private static Measurement Stack(Element[] items, Size space, PageContext page)
    {
        var height = 0.0;
        var measurement = default(Measurement);
        foreach (var item in items)
        {
            measurement = item.Measure(new Size(space.Width, space.Height - height), page);
            if (measurement.Fit != Fit.Full)
            {
                return measurement;
            }

            height += measurement.Size.Height;
        }

        return measurement.WithSize(new Size(space.Width, height));
    }
}
