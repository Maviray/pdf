using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Elements;

// ShrinkToFit (spec TR-05; P3.18 plan, rulings 8 and 12): the child drawn at the largest scale, 1 or a multiple of 1/1024,
// at which it fits in full in the space over the scale.
public sealed class ShrinkToFitTests
{
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly Size Space = new(100, 40);

    [Fact]
    public void AChildThatFitsIsDrawnAtFullSize()
    {
        var (measurement, calls) = ElementCanvas.Draw(new ShrinkToFit(Block(50, 20)), Space);

        Assert.Equal((Fit.Full, new Size(50, 20), "ShrinkToFit"), (measurement.Fit, measurement.Size, measurement.Source.Path));
        Assert.Equal(Transform.Identity, calls[0].Transform);
    }

    [Fact]
    public void AChildTooLargeIsDrawnAtTheLargestScaleThatFits()
    {
        var (measurement, calls) = ElementCanvas.Draw(new ShrinkToFit(Block(200, 50)), Space);

        Assert.Equal((Fit.Full, new Size(100, 25)), (measurement.Fit, measurement.Size));
        Assert.Equal(new Transform(0.5, 0, 0, 0.5, 0, 0), calls[0].Transform);
    }

    // 300 s must be at most 100, so s is at most 1/3: 341/1024, as 342/1024 leaves 299.4 pt for 300.
    [Fact]
    public void TheScaleIsAMultipleOfA1024th()
    {
        var measurement = new ShrinkToFit(Block(300, 10)).Measure(Space, Page());

        Assert.Equal((Fit.Full, new Size(99.90234375, 3.330078125)), (measurement.Fit, measurement.Size));
    }

    // At 1/1024 the child gets 102,400 pt of width, half of what it needs.
    [Fact]
    public void NoScaleThatFitsIsNone()
    {
        var measurement = new ShrinkToFit(Block(200_000, 10)).Measure(Space, Page());

        Assert.Equal(
            (Fit.None, "ShrinkToFit", "it doesn't fit in full even at the smallest scale, 1/1024."),
            (measurement.Fit, measurement.Source.Path, measurement.Reason));
    }

    // A row throws where its widths don't fit, instead of saying that nothing does.
    [Fact]
    public void AChildThatThrowsAtFullSizeIsShrunk()
    {
        var (measurement, calls) = ElementCanvas.Draw(new ShrinkToFit(FixedRow(120, 80, 30)), Space);

        Assert.Equal((Fit.Full, new Size(100, 15)), (measurement.Fit, measurement.Size));
        Assert.Equal(new Transform(0.5, 0, 0, 0.5, 0, 0), calls[0].Transform);
    }

    // An alignment and a row's Auto item draw it at the size that it measured (L-03).
    [Fact]
    public void ARowHasTheSameScaleAtItsOwnSize()
    {
        var element = new ShrinkToFit(FixedRow(50, 30, 80));

        var (measurement, calls) = ElementCanvas.Draw(element, element.Measure(Space, Page()).Size);

        Assert.Equal((Fit.Full, new Size(40, 40)), (measurement.Fit, measurement.Size));
        Assert.Equal(new Transform(0.5, 0, 0, 0.5, 0, 0), calls[0].Transform);
    }

    // The box is (100 / s - 20) / 0.7 high, and the block fits in it from 640/1024 down. The padding shrinks too, so at the
    // smallest scale the same width needs more height, 142.85 pt instead of 137.5.
    [Fact]
    public void APaddedBoxOfARatioHasTheSameScaleAtItsOwnSize()
    {
        var element = new ShrinkToFit(PaddedBox(Block(50, 200)));

        var size = element.Measure(new Size(100, 150), Page()).Size;
        var (measurement, calls) = ElementCanvas.Draw(element, size);

        Assert.Equal((100, 142.85), (size.Width, Math.Round(size.Height, 2)));
        Assert.Equal((Fit.Full, size), (measurement.Fit, measurement.Size));
        Assert.Equal(new Transform(0.625, 0, 0, 0.625, 0, 0), calls[0].Transform);
    }

    // At an infinite width the box gets its width from the height, and at its own size the height from the width.
    [Fact]
    public void APaddedBoxOfARatioInAnAutoItemHasAScaleAtItsOwnSize()
    {
        var element = new ShrinkToFit(PaddedBox(Block(50, 200)));

        var size = element.Measure(new Size(double.PositiveInfinity, 150), Page()).Size;
        var (measurement, calls) = ElementCanvas.Draw(element, size);

        Assert.Equal((Fit.Full, size), (measurement.Fit, measurement.Size));
        Assert.InRange(calls[0].Transform!.Value.A, 0.6, 0.7);
    }

    // The second column is as wide as its block, 60, and the inner column's row, 80 wide, goes to the third one. If the inner
    // column went there whole, the last block would have no room. The column would do that if the space of another scale were
    // the whole space to it. The space is a little higher than the element, so its own size is another one to ask in.
    [Fact]
    public void ColumnsAreDrawnAsTheyWereMeasured()
    {
        var inner = new Column([Block(50, 20), FixedRow(50, 30, 20)], 0);
        var column = new Column([Block(60, 40), Block(60, 20), new Align(HorizontalAlignment.Left, null, inner), Block(30, 20)], 0);
        var element = new ShrinkToFit(new Columns(3, 0, new Align(HorizontalAlignment.Center, null, column)));

        var (_, calls) = ElementCanvas.Draw(element, new Size(200, 25.01));

        Assert.Equal([60.0, 60, 50, 10, 10, 30], calls.Where(call => call.Kind == "Rectangle").Select(call => call.Width));
    }

    // The block takes a large space only where that is taller than wide, as the whole space is and its own size isn't.
    [Fact]
    public void AChildWithNoScaleAtItsOwnSizeTakesTheWholeSpace()
    {
        var element = new ShrinkToFit(new UprightBlock(150, 50));
        var space = new Size(100, 150);

        var size = element.Measure(space, Page()).Size;
        var (measurement, calls) = ElementCanvas.Draw(element, size);

        Assert.Equal(space, size);
        Assert.Equal((Fit.Full, space), (measurement.Fit, measurement.Size));
        Assert.Equal(new Transform(682 / 1024.0, 0, 0, 682 / 1024.0, 0, 0), calls[0].Transform);
    }

    // At an infinite width the box of a ratio takes the height that the block leaves. In any width it is higher than that, and
    // only 1/1024 would fit, which no one can read.
    [Fact]
    public void AnAutoItemWhoseSizeHasNoScaleIsNone()
    {
        var column = new Column([new ShrinkToFit(Block(90, 70)), new AspectRatio(1 / 3.0, Block(30, 90))], 0);

        var measurement = new ShrinkToFit(column).Measure(new Size(double.PositiveInfinity, 150), Page());

        Assert.Equal((Fit.None, "ShrinkToFit"), (measurement.Fit, measurement.Source.Path));
        Assert.Equal(
            "no scale fits it in full in the size that it takes. "
            + "Give it a width and a height, which a Row's Auto item, an element in a line of text and an item of a wrap don't.",
            measurement.Reason);
    }

    // A row in a wrap asks its items in an unbounded height, and draws them at its own. The turned box is 1.5 times as high
    // as wide, so in a height of 185 it would be wider than 120 at every scale.
    [Fact]
    public void DrawnHigherThanItMeasuredItKeepsItsSize()
    {
        var element = TurnedBox();

        Assert.Equal(new Size(120, 180), element.Measure(new Size(120, double.PositiveInfinity), Page()).Size);

        Assert.Equal(DrawnIn(TurnedBox(), new Size(120, 180)), DrawnIn(element, new Size(120, 185)));
    }

    // It forgets the size that it gave, so a later draw can't take it.
    [Fact]
    public void ResetItHasGivenNoSize()
    {
        var element = TurnedBox();
        _ = element.Measure(new Size(120, double.PositiveInfinity), Page());

        element.Reset();

        Assert.Throws<LayoutException>(() => DrawnIn(element, new Size(120, 185)));
    }

    // In a space that is taller than wide the block fits at 682/1024, and the element takes the whole of it, 100 x 150. In a
    // lower one it fits at no scale, and the size that was given before would reach below the space.
    [Fact]
    public void DrawnLowerThanItMeasuredItThrowsWhereNoScaleFits()
    {
        var element = new ShrinkToFit(new UprightBlock(150, 50));
        Assert.Equal(new Size(100, 150), element.Measure(new Size(100, 150), Page()).Size);

        Assert.Throws<LayoutException>(() => DrawnIn(element, new Size(100, 90)));
    }

    [Fact]
    public void InAnUnboundedHeightItsSizeIsFiniteAndHasAScale()
    {
        var element = new ShrinkToFit(new Padding(17, 17, 17, 17, new QuarterTurn(left: true, new AspectRatio(0.33, Block(72, 120)))));

        var size = element.Measure(new Size(70, double.PositiveInfinity), Page()).Size;
        var (measurement, calls) = ElementCanvas.Draw(element, size);

        Assert.True(double.IsFinite(size.Height));
        Assert.Equal((Fit.Full, size), (measurement.Fit, measurement.Size));
        Assert.Contains(calls, call => call.Kind == "Rectangle");
    }

    // A parent asks often in the same space, and each answer takes up to twelve measurements of the child.
    [Fact]
    public void AskedAgainItDoesNotAskTheChildUntilItIsDrawnOrReset()
    {
        var child = new CallCounter(Block(200, 10));
        var element = new ShrinkToFit(child);
        var page = Page();

        var first = element.Measure(Space, page);
        var measures = child.Measures;
        Assert.Equal(first.Size, element.Measure(Space, page).Size);
        Assert.Equal(measures, child.Measures);

        element.Measure(Space, Page());
        Assert.Equal(measures * 2, child.Measures);

        element.Draw(Space, NullCanvas.Instance, page);
        Assert.Equal(measures * 2, child.Measures);
        element.Measure(Space, page);
        Assert.Equal(measures * 3, child.Measures);

        element.Reset();
        element.Measure(Space, page);
        Assert.Equal(measures * 4, child.Measures);
    }

    [Fact]
    public void AnErrorAtEveryScaleIsTheOneAtFullSize()
    {
        var element = new ShrinkToFit(new Columns(2, 10, Block(10, 10)));

        var error = Assert.Throws<LayoutException>(() => element.Measure(new Size(double.PositiveInfinity, 40), Page()));

        Assert.Equal(("Page 1 > ShrinkToFit > Columns", 40), (error.ElementPath, error.AvailableHeight));
    }

    // It hasn't given a size. Drawn at full size, a part of the child would be lost without an error.
    [Fact]
    public void DrawnWhereNoScaleFitsItThrows()
    {
        var error = Assert.Throws<LayoutException>(() => ElementCanvas.Draw(new ShrinkToFit(Block(200_000, 10)), Space));

        Assert.Equal("Page 1 > ShrinkToFit: it doesn't fit in full even at the smallest scale, 1/1024.", error.Message);
    }

    private static ShrinkToFit TurnedBox() => new(new QuarterTurn(left: true, new AspectRatio(1.5, Block(20, 10))));

    private static List<CanvasCall> DrawnIn(ShrinkToFit element, Size space)
    {
        var canvas = new RecordingCanvas();
        canvas.BeginPage(200, 200);
        element.Draw(space, canvas, Page());
        return [.. canvas.Pages[0].Calls];
    }

    private static Row FixedRow(double first, double second, double height) => new(
        [new RowItem(RowItemKind.Fixed, first, Block(10, height)), new RowItem(RowItemKind.Fixed, second, Block(10, 10))], 0);

    private static Padding PaddedBox(Element child) => new(10, 10, 10, 10, new AspectRatio(0.7, child));

    private static FixedBlock Block(double width, double height) => new("Block", width, height, Blue);

    private static PageContext Page() => new(1, 1, isRenderPass: true);

    /// <summary>A block that fits in a space wider than 1,000 points only where that is taller than wide.</summary>
    private sealed class UprightBlock(double width, double height) : Element("Upright")
    {
        public override Measurement Measure(Size available, PageContext page) =>
            available.Width >= width && available.Height >= height && (available.Width <= 1000 || available.Height > available.Width)
                ? Measurement.Full(new Size(width, height), this)
                : Measurement.None(this, available);

        public override bool Draw(Size available, ICanvas canvas, PageContext page)
        {
            canvas.FillRectangle(0, 0, width, height, Blue);
            return true;
        }

        public override void Reset()
        {
        }
    }
}
