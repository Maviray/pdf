using Maviray.Pdf.Fluent.Nodes;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Elements;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Fluent;

// The container calls of L-02 on IContainer: each makes its element, checks its arguments at the call, and takes one child.
public sealed class ContainerExtensionsTests
{
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly Size Space = new(495, 742);

    [Fact]
    public void PaddingInsetsItsChild()
    {
        var root = new ContainerSlot();
        Put(root.PaddingLeft(3).PaddingTop(4).PaddingHorizontal(1).PaddingVertical(2).Padding(5), Block(10, 10));

        var call = Single(root);

        Assert.Equal((3 + 1 + 5.0, 4 + 2 + 5.0), (call.X, call.Y));
    }

    [Fact]
    public void AUnitOverloadEqualsThePointOne()
    {
        var inches = new ContainerSlot();
        var points = new ContainerSlot();
        Put(inches.Padding(1, Unit.Inch).Width(25.4, Unit.Millimetre), new SpaceProbe("Probe", 1, 1, Blue));
        Put(points.Padding(72).Width(72), new SpaceProbe("Probe", 1, 1, Blue));

        Assert.Equal(Single(points), Single(inches));
    }

    [Fact]
    public void ChainedAlignmentsCombine()
    {
        var root = new ContainerSlot();
        Put(root.AlignRight().AlignBottom(), Block(50, 20));

        var (_, calls) = ElementCanvas.Draw(Build(root), new Size(200, 100));

        Assert.Equal((150.0, 80.0), (calls[0].X, calls[0].Y));
    }

    [Fact]
    public void SizeLimitsBackgroundsBordersAndLinesMakeTheirElements()
    {
        var root = new ContainerSlot();
        var red = Color.FromRgb(255, 0, 0);
        root.Column(column =>
        {
            Put(column.Item().Width(100).Height(20).Background(red), Block(10, 10));
            Put(column.Item().BorderLeft(2, Color.Black, stretch: false), Block(10, 10));
            column.Item().HorizontalLine(1, Color.Black);
        });

        var calls = ElementCanvas.Draw(Build(root), Space).Calls;

        Assert.Equal(new CanvasCall("Rectangle", 0, 0, 100, 20, red.ToDevice()), calls[0]);
        Assert.Equal(new CanvasCall("Rectangle", 0, 20, 2, 10, Color.Black.ToDevice()), calls[^2]);
        Assert.Equal(new CanvasCall("Rectangle", 0, 30, 495, 1, Color.Black.ToDevice()), calls[^1]);
    }

    [Fact]
    public void ColumnAndRowBuildersPlaceTheirItems()
    {
        var root = new ContainerSlot();
        root.Row(row =>
        {
            row.Spacing(5);
            Put(row.Fixed(100), new SpaceProbe("A", 10, 10, Blue));
            Put(row.Auto(), new SpaceProbe("B", 60, 10, Blue));
            Put(row.Flex(1), new SpaceProbe("C", 10, 10, Blue));
            Put(row.Flex(3), new SpaceProbe("D", 10, 10, Blue));
        });

        var calls = ElementCanvas.Draw(Build(root), Space).Calls;

        Assert.Equal([(0.0, 100.0), (105, 60), (170, 80), (255, 240)], calls.Select(call => (call.X, call.Width)));
    }

    [Fact]
    public void AColumnSpacesItsItems()
    {
        var root = new ContainerSlot();
        root.Column(column =>
        {
            column.Spacing(0.5, Unit.Centimetre);
            Put(column.Item(), Block(10, 10));
            Put(column.Item(), Block(10, 10));
        });

        var calls = ElementCanvas.Draw(Build(root), Space).Calls;

        Assert.Equal(10 + (72 / 2.54 * 0.5), calls[1].Y, 9);
    }

    [Fact]
    public void APageBreakMakesItsElement()
    {
        var root = new ContainerSlot();
        root.PageBreak();

        Assert.Equal(Fit.Partial, Build(root).Measure(Space, new PageContext(1, 1, isRenderPass: true)).Fit);
    }

    // RequireSpace(1, Unit.Inch) is 72 pt: 71 pt are less, and the 30 lines don't fit there, so it is None.
    [Fact]
    public void KeepTogetherAndRequireSpaceMakeTheirElements()
    {
        var keep = new ContainerSlot();
        var require = new ContainerSlot();
        var inch = new ContainerSlot();
        Put(keep.KeepTogether(), Block(10, 10));
        Put(require.RequireSpace(200), Lines());
        Put(inch.RequireSpace(1, Unit.Inch), Lines());
        var page = new PageContext(1, 1, isRenderPass: true);

        var kept = Build(keep);
        var required = Build(require).Measure(new Size(495, 150), page);
        var inches = Build(inch);

        Assert.Equal(("KeepTogether", Fit.Full), (kept.Name, kept.Measure(Space, page).Fit));
        Assert.Equal((Fit.None, "RequireSpace"), (required.Fit, required.Source.Path));
        Assert.Equal(Fit.None, inches.Measure(new Size(495, 71), page).Fit);
        Assert.Equal(Fit.Partial, inches.Measure(new Size(495, 72), page).Fit);
    }

    [Fact]
    public void ASecondChildThrows()
    {
        var root = new ContainerSlot();
        root.PageBreak();

        Assert.Throws<InvalidOperationException>(() => root.PageBreak());
        Assert.Throws<InvalidOperationException>(() => root.Padding(1));
    }

    [Fact]
    public void AForeignContainerThrows() => Assert.Throws<ArgumentException>(() => new ForeignContainer().Padding(1));

    [Fact]
    public void ANullContainerThrows() => Assert.Throws<ArgumentNullException>(() => ((IContainer)null!).Padding(1));

    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void BadLengthsThrowNamingTheParameter(double length)
    {
        var root = new ContainerSlot();

        Assert.Equal("all", Assert.Throws<ArgumentOutOfRangeException>(() => root.Padding(length)).ParamName);
        Assert.Equal("width", Assert.Throws<ArgumentOutOfRangeException>(() => root.Width(length)).ParamName);
        Assert.Equal("thickness", Assert.Throws<ArgumentOutOfRangeException>(() => root.HorizontalLine(length, Color.Black)).ParamName);
        Assert.Equal("height", Assert.Throws<ArgumentOutOfRangeException>(() => root.RequireSpace(length)).ParamName);
        Assert.Equal("gap", Assert.Throws<ArgumentOutOfRangeException>(() => root.Columns(2, length)).ParamName);

        // A wrap's node is set before its compose runs, so each call takes a new container.
        Assert.Equal("spacing", Assert.Throws<ArgumentOutOfRangeException>(() => new ContainerSlot().Wrap(wrap => wrap.Spacing(length))).ParamName);
        Assert.Equal("spacing", Assert.Throws<ArgumentOutOfRangeException>(() => new ContainerSlot().Wrap(wrap => wrap.HorizontalSpacing(length))).ParamName);
        Assert.Equal("spacing", Assert.Throws<ArgumentOutOfRangeException>(() => new ContainerSlot().Wrap(wrap => wrap.VerticalSpacing(length))).ParamName);
    }

    // FL-02's wrap: 1 cm is 28.3465 points, so two blocks of 200 take 428.3465 of 495, and the third starts the next
    // line, 0.5 cm below the first, which is 20 high.
    [Fact]
    public void AWrapBuilderPlacesItsItems()
    {
        var places = WrapPlaces(wrap => wrap.HorizontalSpacing(1, Unit.Centimetre).VerticalSpacing(0.5, Unit.Centimetre).AlignRight().AlignBottom());

        (double X, double Y)[] expected = [(66.6535, 10), (295, 0), (295, 34.1732)];
        Assert.Equal(expected.Length, places.Count);
        for (var k = 0; k < expected.Length; k++)
        {
            Assert.Equal(expected[k].X, places[k].X, 1e-4);
            Assert.Equal(expected[k].Y, places[k].Y, 1e-4);
        }
    }

    [Fact]
    public void AWrapsDefaultsAreNoSpacingLeftAndTop() => Assert.Equal([(0d, 0d), (200, 0), (0, 20)], WrapPlaces(_ => { }));

    [Fact]
    public void SpacingSetsBothSpacings() => Assert.Equal([(0d, 0d), (210, 0), (0, 30)], WrapPlaces(wrap => wrap.Spacing(10)));

    [Fact]
    public void AWrapNeedsItsCompose() =>
        Assert.Equal("compose", Assert.Throws<ArgumentNullException>(() => new ContainerSlot().Wrap(null!)).ParamName);

    // FL-01's columns share the width the gaps leave: in 495, a gap of 1 cm leaves two columns 233.3268 wide, so the
    // second starts at 261.6732. 74 lines of 10 fill the first column of 742.
    [Fact]
    public void ColumnsTakeAGapInAnyUnit()
    {
        var centimetre = new ContainerSlot();
        Put(centimetre.Columns(2, 1, Unit.Centimetre), new SplittingBlock("Lines", 100, 10, 100, Blue));
        var points = new ContainerSlot();
        Put(points.Columns(2, 12), new SplittingBlock("Lines", 100, 10, 100, Blue));

        var calls = ElementCanvas.Draw(Build(centimetre), Space).Calls;
        var second = calls.Where(call => call.X > 0).ToList();

        Assert.Equal(74, calls.Count(call => call.X == 0));
        Assert.Equal(26, second.Count);
        Assert.All(second, call => Assert.Equal(261.6732, call.X, 1e-4));
        Assert.Equal([0d, 253.5], ElementCanvas.Draw(Build(points), Space).Calls.Select(call => call.X).Distinct());
    }

    [Fact]
    public void AColumnsCountBelowOneThrows()
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => new ContainerSlot().Columns(0));

        Assert.Equal("count", error.ParamName);
        Assert.StartsWith("There must be one column or more.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AFlexWeightMustBePositive()
    {
        var root = new ContainerSlot();

        root.Row(row => Assert.Equal("weight", Assert.Throws<ArgumentOutOfRangeException>(() => row.Flex(0)).ParamName));
    }

    private static FixedBlock Block(double width, double height) => new("Block", width, height, Blue);

    // Blocks 200 x 10, 200 x 20 and 200 x 10 in a wrap with the given settings, and where each is drawn.
    private static List<(double X, double Y)> WrapPlaces(Action<WrapBuilder> settings)
    {
        var root = new ContainerSlot();
        root.Wrap(wrap =>
        {
            settings(wrap);
            Put(wrap.Item(), Block(200, 10));
            Put(wrap.Item(), Block(200, 20));
            Put(wrap.Item(), Block(200, 10));
        });

        return [.. ElementCanvas.Draw(Build(root), Space).Calls.Select(call => (call.X, call.Y))];
    }

    private static SplittingBlock Lines() => new("Lines", 100, 10, 30, Blue);

    private static void Put(IContainer container, Element element) => ((ContainerSlot)container).Set(new ElementNode(element));

    private static Element Build(ContainerSlot root) => root.Build(new BuildContext(new TextStyle(), new FontRegistry()));

    private static CanvasCall Single(ContainerSlot root) => Assert.Single(ElementCanvas.Draw(Build(root), Space).Calls);

}
