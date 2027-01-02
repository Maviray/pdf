using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Text;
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

    // A column draws it at its own width. The inner element shrinks its block to 602/1024, 22.93 wide, and the outer one is at
    // 833/1024. In its own width and the height of the space, 834/1024 fits too, as the inner element is then a little
    // smaller. The outer one would be higher than it measured, and a column would have no room left for its next item (#286).
    [Fact]
    public void InItsOwnWidthItKeepsItsScaleAndItsSize()
    {
        var element = Nested();
        var page = Page();
        var size = element.Measure(new Size(230, 57), page).Size;

        Assert.Equal(size, element.Measure(new Size(size.Width, 57), page).Size);
        Assert.Equal(833 / 1024.0, DrawnIn(element, size, page)[0].Transform!.Value.A);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(0.5, 0.5)]
    public void BetweenItsSizeAndTheSpaceItKeepsItsScaleAndItsSize(double across, double down)
    {
        var element = Nested();
        var page = Page();
        var size = element.Measure(new Size(230, 57), page).Size;
        var between = new Size(size.Width + (across * (230 - size.Width)), size.Height + (down * (57 - size.Height)));

        Assert.Equal(size, element.Measure(between, page).Size);
        Assert.Equal(833 / 1024.0, DrawnIn(element, between, page)[0].Transform!.Value.A);
    }

    // The space holds the element's size only from there on. In a smaller one it looks for its scale again, as on another page
    // and in a space that it hasn't searched.
    [Fact]
    public void InASpaceTooSmallForItsSizeItLooksForItsScaleAgain()
    {
        var element = Nested();
        var page = Page();
        _ = element.Measure(new Size(230, 57), page);

        Assert.Equal(Nested().Measure(new Size(15, 57), Page()).Size, element.Measure(new Size(15, 57), page).Size);
    }

    [Fact]
    public void OnAnotherPageItLooksForItsScaleAgain()
    {
        var element = Nested();
        var own = new Size(element.Measure(new Size(230, 57), Page()).Size.Width, 57);

        Assert.Equal(Nested().Measure(own, Page()).Size, element.Measure(own, Page()).Size);
    }

    [Fact]
    public void TheLastSpaceThatItSearchedCounts()
    {
        var element = Nested();
        var page = Page();
        _ = element.Measure(new Size(230, 40), page);
        var size = element.Measure(new Size(230, 57), page).Size;

        Assert.Equal(size, element.Measure(new Size(size.Width, 57), page).Size);
    }

    // The innermost one is asked through two others, at the scale that each of them found. They keep their scales only if it
    // keeps its own, where they are measured again and where they are drawn.
    [Fact]
    public void TheOnesInsideKeepTheirScalesToo()
    {
        var inner = new Column([SizeLimit.MaxHeight(20, new ShrinkToFit(Block(20, 20))), Block(10, 20)], 5);
        var element = new ShrinkToFit(new Column([SizeLimit.MaxHeight(40, new ShrinkToFit(inner)), Block(10, 20)], 5));
        var page = Page();
        var size = element.Measure(new Size(200, 40), page).Size;

        Assert.Equal(size, element.Measure(new Size(size.Width, 40), page).Size);
        Assert.Equal(3, DrawnIn(element, size, page).Count(call => call.Kind == "Rectangle"));
    }

    // In an unbounded width the row is as wide as its item, and in any other it takes the width.
    [Fact]
    public void ARowWithAFlexItemTakesAWiderSpaceAtTheSameScale()
    {
        var fill = new Row([new RowItem(RowItemKind.Flex, 1, Block(50, 20))], 0);
        var column = new Column([new ShrinkToFit(Block(40, 40)), new ShrinkToFit(fill)], 0);
        var element = new ShrinkToFit(new Column([new ShrinkToFit(Block(10, 30)), new ShrinkToFit(column)], 0));
        var page = Page();
        var size = element.Measure(new Size(double.PositiveInfinity, 30), page).Size;

        var wider = element.Measure(new Size(size.Width + 10, 30), page).Size;

        Assert.Equal((size.Width + 10, size.Height), (wider.Width, wider.Height));
    }

    // The image takes its own size in an unbounded width, and in any other the width, and the height that it then has. That is
    // more than it measured, so the size that it gave doesn't hold it.
    [Fact]
    public void AnImageThatIsHigherInAWiderSpaceTakesItsHeight()
    {
        var element = new ShrinkToFit(new ImageElement(RasterImage.Read(TestImages.Bytes("rgb.jpg")), ImageFit.Width));
        var page = Page();
        var size = element.Measure(new Size(double.PositiveInfinity, 1000), page).Size;

        var twice = element.Measure(new Size(2 * size.Width, 1000), page).Size;

        Assert.Equal((2 * size.Width, 2 * size.Height), (twice.Width, twice.Height));
    }

    // The smallest scale needs more width for the same height here, 127.98 and not 119.17, and the size holds both (#281).
    [Fact]
    public void AnElementWiderThanItsScaleNeedsStaysSo()
    {
        var element = new ShrinkToFit(new Padding(8, 8, 8, 8, new QuarterTurn(left: true, new AspectRatio(0.5, Block(100, 90)))));
        var page = Page();
        var size = element.Measure(new Size(365, 64), page).Size;

        Assert.Equal((127.98, 64), (Math.Round(size.Width, 2), size.Height));
        Assert.Equal(size, element.Measure(new Size(size.Width + 1, 64), page).Size);
    }

    // A parent's sums can be a rounding short of the size. The answer still fits in the space.
    [Fact]
    public void ItsSizeIsNeverLargerThanTheSpace()
    {
        var element = Nested();
        var page = Page();
        var size = element.Measure(new Size(230, 57), page).Size;
        var less = new Size(size.Width - 1e-9, size.Height - 1e-9);

        Assert.Equal(less, element.Measure(less, page).Size);
    }

    // Columns and ShrinkToFits inside remember the spaces of a page. So each scale has a page of its own, and in a space inside
    // the first one, the scale that was found is tried on its page.
    [Fact]
    public void EachScaleIsTriedOnAPageOfItsOwn()
    {
        var log = new PageLog(Block(300, 10));
        var element = new ShrinkToFit(log);
        var page = Page();
        var size = element.Measure(Space, page).Size;
        var found = log.Asked.Single(asked => asked.Space.Width == Space.Width * 1024 / 341).Page;

        Assert.Equal(log.Asked.Count, log.Asked.Select(asked => asked.Page).Distinct().Count());

        _ = element.Measure(size, page);
        Assert.Same(found, log.Asked[^1].Page);
    }

    // The scales at which a text with an element in a line fits have gaps between them, as the lines are others at each. The
    // search ends at one of several, and in the text's own width at another (#286).
    [Fact]
    public void ATextWithAnElementInALineKeepsItsSizeInItsOwnWidth()
    {
        var element = new ShrinkToFit(TextAround(Text(Run(string.Join(' ', Enumerable.Range(1, 40).Select(number => $"word{number}"))))));
        var page = Page();
        var size = element.Measure(new Size(380, 20), page).Size;

        Assert.Equal(size, element.Measure(new Size(size.Width, 20), page).Size);
        Assert.Equal(size, element.Measure(size, page).Size);
    }

    // A row asks its Auto item in an unbounded width, when it is measured and again in its own height when it is drawn. Here
    // the element gives the size that it has at the smallest scale (#281), and it is wider at the scale that it found.
    [Fact]
    public void InAnUnboundedWidthItIsNotWiderTheSecondTime()
    {
        var element = new ShrinkToFit(PaddedBox(Block(50, 200)));
        var page = Page();
        var size = element.Measure(new Size(double.PositiveInfinity, 150), page).Size;

        Assert.Equal(size.Width, element.Measure(new Size(double.PositiveInfinity, 150 + 1e-9), page).Size.Width, 6);
        Assert.Equal(size.Width, element.Measure(new Size(double.PositiveInfinity, 150 - 1e-9), page).Size.Width, 6);
    }

    // What it found in one space says nothing about a larger one, or about another page.
    [Fact]
    public void InALargerSpaceOrOnAnotherPageItLooksForItsScaleAgain()
    {
        var element = new ShrinkToFit(Block(200, 50));
        var page = Page();

        Assert.Equal(new Size(50, 12.5), element.Measure(new Size(50, 40), page).Size);
        Assert.Equal(new Size(100, 25), element.Measure(new Size(100, 40), page).Size);
        Assert.Equal(new Size(100, 25), element.Measure(new Size(100, 25), Page()).Size);
        Assert.Equal(new Size(50, 12.5), element.Measure(new Size(50, 25), page).Size);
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

    private static ShrinkToFit Nested() => new(new Column([SizeLimit.MaxHeight(20, new ShrinkToFit(Block(39, 34))), Block(18, 47)], 3));

    private static TextElement TextAround(Element inline) =>
        Text([new TextInline(inline, InlineAlignment.Baseline)], Run("Note: "), new TextRun(TextRunKind.Inline, "", new TextStyle()), Run(" End."));

    private static TextRun Run(string text) => new(TextRunKind.Text, text, new TextStyle());

    private static TextElement Text(params TextRun[] runs) => Text(null, runs);

    private static TextElement Text(TextInline[]? inlines, params TextRun[] runs)
    {
        var style = new TextStyle().FontFamily("Noto Sans").FontSize(10);
        return new(runs, style, new TextStyle(), TextAlignment.Left, new FontRegistry().RegisterNotoSans(), inlines: inlines);
    }

    private static List<CanvasCall> DrawnIn(ShrinkToFit element, Size space, PageContext? page = null)
    {
        var canvas = new RecordingCanvas();
        canvas.BeginPage(200, 200);
        element.Draw(space, canvas, page ?? Page());
        return [.. canvas.Pages[0].Calls];
    }

    private static Row FixedRow(double first, double second, double height) => new(
        [new RowItem(RowItemKind.Fixed, first, Block(10, height)), new RowItem(RowItemKind.Fixed, second, Block(10, 10))], 0);

    private static Padding PaddedBox(Element child) => new(10, 10, 10, 10, new AspectRatio(0.7, child));

    private static FixedBlock Block(double width, double height) => new("Block", width, height, Blue);

    private static PageContext Page() => new(1, 1, isRenderPass: true);

    /// <summary>Passes each measure to its child, and keeps its space and its page.</summary>
    private sealed class PageLog(Element child) : Element("Log")
    {
        public List<(Size Space, PageContext Page)> Asked { get; } = [];

        public override Measurement Measure(Size available, PageContext page)
        {
            Asked.Add((available, page));
            return child.Measure(available, page);
        }

        public override bool Draw(Size available, ICanvas canvas, PageContext page) => child.Draw(available, canvas, page);

        public override void Reset() => child.Reset();
    }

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
