using Maviray.Pdf.Elements;
using Maviray.Pdf.Fluent.Nodes;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Fluent;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Elements;

// The list's geometry (spec LS-01), on a recording canvas. The text is the built-in 12 pt Noto Sans, in which a bullet is
// 0.376 em wide, a digit 0.572 and a full stop 0.268, and a line is 16.344 high. Pages through LayoutEngine are 595 x 842
// with margins of 50, so the content is 495 x 742 at (50, 50).
public sealed class ListTests
{
    private const double Gap = 6;
    private const double Bullet = 0.376 * 12;
    private const double Digit = 0.572 * 12;
    private const double Stop = 0.268 * 12;
    private const double Line = 16.344;

    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly Size Space = new(495, 742);
    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    [Fact]
    public void BulletsStandAtTheLeftEdge()
    {
        var (measurement, calls) = Draw(list => Blocks(list, (100, 50), (200, 30)));

        Assert.Equal((Fit.Full, Bullet + Gap + 200, 80.0), (measurement.Fit, Math.Round(measurement.Size.Width, 6), measurement.Size.Height));
        Assert.Equal([("\u2022", 0.0, 0.0), ("\u2022", 0, 50)], Markers(calls).Select(marker => (marker.Text, marker.Left, marker.Top)));
        Assert.All(Boxes(calls), box => Assert.Equal(Bullet + Gap, box.X, 1e-6));
    }

    [Theory]
    [InlineData(NumberFormat.Decimal, 9, "9.", "10.")]
    [InlineData(NumberFormat.LowerRoman, 8, "viii.", "ix.")]
    [InlineData(NumberFormat.UpperRoman, 3, "III.", "IV.")]
    [InlineData(NumberFormat.LowerLetters, 26, "z.", "aa.")]
    [InlineData(NumberFormat.UpperLetters, 1, "A.", "B.")]
    public void NumbersEndAtOneEdge(NumberFormat format, int start, string first, string second)
    {
        var (_, calls) = Draw(list => Blocks(list.Numbered(format, start), (100, 50), (100, 50)));

        var markers = Markers(calls);
        Assert.Equal([first, second], markers.Select(marker => marker.Text));
        Assert.Equal(markers[0].Right, markers[1].Right, 1e-6);
        Assert.Equal(0, markers.Min(marker => marker.Left), 1e-6);
        Assert.All(Boxes(calls), box => Assert.Equal(markers[0].Right + Gap, box.X, 1e-6));
    }

    [Theory]
    [InlineData(40, 40, 34)]
    [InlineData((2 * Digit) + Stop + 2, (2 * Digit) + Stop + 2, (2 * Digit) + Stop)]
    [InlineData((2 * Digit) + Stop, (2 * Digit) + Stop, (2 * Digit) + Stop)]
    [InlineData((2 * Digit) + Stop - 0.1, (2 * Digit) + Stop + Gap, (2 * Digit) + Stop)]
    [InlineData(0, (2 * Digit) + Stop + Gap, (2 * Digit) + Stop)]
    public void ASetIndentHoldsWhereTheWidestNumberFits(double set, double indent, double right)
    {
        var (_, calls) = Draw(list => Blocks(list.Numbered(start: 9).Indent(set), (100, 50), (100, 50)));

        Assert.All(Boxes(calls), box => Assert.Equal(indent, box.X, 1e-6));
        Assert.All(Markers(calls), marker => Assert.Equal(right, marker.Right, 1e-6));
    }

    [Fact]
    public void ABulletStaysAtTheEdgeOfAWideIndent()
    {
        var (_, calls) = Draw(list => Blocks(list.Indent(1, Unit.Inch), (100, 50)));

        Assert.Equal(0, Assert.Single(Markers(calls)).Left);
        Assert.Equal(72, Assert.Single(Boxes(calls)).X);
    }

    [Fact]
    public void TheMarkersStyleSizesTheGapAndTheItems()
    {
        var (measurement, calls) = Draw(list => Blocks(list.Bullet("-").MarkerStyle(style => style.FontSize(24)), (100, 10), (100, 50)));

        var markers = Markers(calls);
        Assert.Equal([0.0, 2 * Line], markers.Select(marker => Math.Round(marker.Top, 6)));
        Assert.Equal(markers[0].Right + 12, Boxes(calls)[0].X, 1e-6);
        Assert.Equal((2 * Line) + 50, measurement.Size.Height, 1e-6);
    }

    [Fact]
    public void SpacingStandsBetweenItems()
    {
        var (measurement, calls) = Draw(list => Blocks(list.Spacing(10), (100, 50), (100, 30), (100, 20)));

        Assert.Equal(120, measurement.Size.Height);
        Assert.Equal([0.0, 60, 100], Markers(calls).Select(marker => marker.Top));
    }

    [Fact]
    public void AnItemWithoutHeightGivesItsNumberToTheNext()
    {
        var (measurement, calls) = Draw(list =>
        {
            list.Numbered(start: 9).Spacing(10);
            Blocks(list, (100, 50));
            _ = list.Item();
            list.Item().ShowWhen(_ => false).Text("hidden");
            Blocks(list, (100, 0), (100, 50));
        });

        Assert.Equal([("9.", 0.0), ("10.", 60)], Markers(calls).Select(marker => (marker.Text, marker.Top)));
        Assert.Equal(110, measurement.Size.Height);
    }

    [Fact]
    public void TheIndentLeavesRoomForEveryNumber()
    {
        // Three items from 8, of which one is hidden: 8. and 9. are drawn, and the indent is 10.'s.
        var (_, calls) = Draw(list =>
        {
            list.Numbered(start: 8);
            list.Item().ShowWhen(_ => false).Text("hidden");
            Blocks(list, (100, 50), (100, 50));
        });

        Assert.Equal(["8.", "9."], Markers(calls).Select(marker => marker.Text));
        Assert.All(Boxes(calls), box => Assert.Equal((2 * Digit) + Stop + Gap, box.X, 1e-6));
    }

    [Fact]
    public void AListWithNothingToShowTakesNoSpace()
    {
        Action<ListBuilder>[] lists = [_ => { }, list => list.Item(), list => list.Numbered().Item().ShowWhen(_ => false).Text("hidden")];
        foreach (var compose in lists)
        {
            var (measurement, calls) = Draw(compose);

            Assert.Equal((Fit.Full, default(Size)), (measurement.Fit, measurement.Size));
            Assert.Empty(calls);
            Assert.Equal((Fit.Full, default(Size)), (List(compose).Measure(default, Page).Fit, List(compose).Measure(default, Page).Size));
        }
    }

    [Fact]
    public void ItSplitsBetweenItsItems()
    {
        // Seven items of 100 fill 700 of 742 points.
        var canvas = Generate(list => Blocks(list.Numbered(), [.. Enumerable.Repeat((100.0, 100.0), 9)]));

        Assert.Equal(["1.", "2.", "3.", "4.", "5.", "6.", "7."], Markers(canvas.Pages[0].Calls).Select(marker => marker.Text));
        Assert.Equal([("8.", 50.0), ("9.", 150)], Markers(canvas.Pages[1].Calls).Select(marker => (marker.Text, marker.Top)));
    }

    [Fact]
    public void ASplitItemHasItsMarkerWhereItStarts()
    {
        var canvas = Generate(list =>
        {
            list.Numbered();
            Blocks(list, (100, 700));
            Put(list.Item(), new SplittingBlock("Lines", 100, 20, 40, Blue));
            Blocks(list, (100, 10));
        });

        Assert.Equal(3, canvas.Pages.Count);
        Assert.Equal([("1.", 50.0), ("2.", 750)], Markers(canvas.Pages[0].Calls).Select(marker => (marker.Text, marker.Top)));
        Assert.Empty(Markers(canvas.Pages[1].Calls));
        Assert.Equal([("3.", 70.0)], Markers(canvas.Pages[2].Calls).Select(marker => (marker.Text, marker.Top)));
        Assert.All(canvas.Pages.SelectMany(page => Boxes(page.Calls)), box => Assert.Equal(50 + Digit + Stop + Gap, box.X, 1e-6));
        Assert.Equal([3, 37, 2], canvas.Pages.Select(page => Boxes(page.Calls).Count));
    }

    [Fact]
    public void AnItemMovesOnWhereItsMarkerDoesntFit()
    {
        // The second item's content, 5 high, would fit in the 12 points left, but its marker doesn't.
        var canvas = Generate(list => Blocks(list, (100, 730), (100, 5)));

        Assert.Single(Markers(canvas.Pages[0].Calls));
        Assert.Single(Boxes(canvas.Pages[0].Calls));
        Assert.Equal(50, Assert.Single(Markers(canvas.Pages[1].Calls)).Top);
        Assert.Equal(50, Assert.Single(Boxes(canvas.Pages[1].Calls)).Y);
    }

    [Fact]
    public void AMarkerWaitsForContentAfterAPageBreak()
    {
        var canvas = Generate(list =>
        {
            list.Numbered();
            Blocks(list, (100, 50));
            list.Item().Column(column =>
            {
                column.Item().PageBreak();
                Put(column.Item(), new FixedBlock("After", 100, 50, Blue));
            });
            Blocks(list, (100, 50));
        });

        Assert.Equal(["1."], Markers(canvas.Pages[0].Calls).Select(marker => marker.Text));
        Assert.Equal([("2.", 50.0), ("3.", 100)], Markers(canvas.Pages[1].Calls).Select(marker => (marker.Text, marker.Top)));
    }

    [Fact]
    public void ANestedListIndentsAndCountsByItself()
    {
        var (_, calls) = Draw(list =>
        {
            list.Numbered();
            Blocks(list, (100, 50));
            list.Item().List(inner => Blocks(inner.Numbered(NumberFormat.LowerLetters), (100, 50), (100, 50)));
            Blocks(list, (100, 50));
        });

        var outer = Digit + Stop + Gap;
        Assert.Equal(["1.", "2.", "a.", "b.", "3."], Markers(calls).Select(marker => marker.Text));
        var boxes = Boxes(calls);
        Assert.Equal([outer, outer], [Math.Round(boxes[0].X, 6), Math.Round(boxes[3].X, 6)]);
        Assert.Equal(boxes[1].X, boxes[2].X);
        Assert.Equal(outer, Markers(calls).Where(marker => marker.Text is "a." or "b.").Min(marker => marker.Left), 1e-6);
    }

    [Fact]
    public void ItShowsAPageCountThatAnItemShows()
    {
        Assert.True(List(list => list.Item().Text(text => text.PageCount())).ShowsPageCount);
        Assert.False(List(list => list.Item().Text("text")).ShowsPageCount);
    }

    [Fact]
    public void ResetStartsItAgain()
    {
        var list = List(builder => Blocks(builder.Numbered(), (100, 50), (100, 50)));

        var first = Texts(list);
        list.Reset();

        Assert.Equal(["1.", "2."], first);
        Assert.Equal(first, Texts(list));

        static IEnumerable<string> Texts(Element list) => Markers(ElementCanvas.Draw(list, Space).Calls).Select(marker => marker.Text);
    }

    [Fact]
    public void KeepsTheContract() => ElementContract.Check(
        () => List(list =>
        {
            list.Numbered(start: 9).Spacing(5);
            Blocks(list, (80, 100));
            Put(list.Item(), new SplittingBlock("B", 100, 12, 30, Blue));
            _ = list.Item();
            list.Item().PageBreak();
            list.Item().Text(string.Join(' ', Enumerable.Repeat("word", 60)));
            list.Item().List(inner => Blocks(inner, (90, 60), (90, 0), (90, 5)));
        }),
        new Size(500, 700), new Size(200, 120), new Size(160, 14));

    // The first items take no height, one of them with a width, so a part of the list can end with those alone. That
    // part, at the size it measures, has to answer as it did in the whole space.
    [Fact]
    public void ItKeepsTheContractWhereItStartsWithoutHeight() => ElementContract.Check(
        () => List(list =>
        {
            _ = list.Item();
            Blocks(list, (90, 0), (80, 100));
            list.Item().Text(string.Join(' ', Enumerable.Repeat("word", 60)));
        }),
        new Size(500, 700), new Size(200, 120), new Size(160, 14));

    [Fact]
    public void AnItemWithoutHeightKeepsItsWidth()
    {
        var (measurement, calls) = Draw(list => Blocks(list, (100, 0)));

        Assert.Equal((Fit.Full, Bullet + Gap + 100, 0.0), (measurement.Fit, Math.Round(measurement.Size.Width, 6), measurement.Size.Height));
        Assert.Empty(Markers(calls));
    }

    [Fact]
    public void AnEmptyListKeepsTheContract() => ElementContract.Check(() => List(_ => { }), new Size(100, 100), new Size(0, 0));

    [Fact]
    public void AnItemThatCantFitNamesItself()
    {
        var content = Assert.Throws<LayoutException>(() => Generate(list => Blocks(list, (100, 50), (100, 800))));
        var marker = Assert.Throws<LayoutException>(() => Generate(list => Blocks(list.MarkerStyle(style => style.FontSize(550)), (10, 50))));

        Assert.Equal("Page 2 > Content > List > Item 2 > Block: it can never fit. The space is 484.49 \u00D7 742 pt, and it needs 100 \u00D7 800 pt.", content.Message);
        Assert.Equal("Page 1 > Content > List > Item 1: it can never fit. The space is 495 \u00D7 742 pt, and it needs 491.8 \u00D7 749.1 pt.", marker.Message);
    }

    [Fact]
    public void ASpaceNarrowerThanTheIndentIsRefused()
    {
        Action<ListBuilder>[] lists = [list => list.Indent(500).Item().Text("text"), list => Blocks(list.Indent(500), (100, 0))];
        foreach (var compose in lists)
        {
            var error = Assert.Throws<LayoutException>(() => Generate(compose));

            Assert.Equal("Page 1 > Content > List > Item 1: its content is indented by 500 pt, and the space is 495 pt wide.", error.Message);
        }
    }

    [Theory]
    [InlineData(NumberFormat.LowerRoman, 3998, "Page 1 > Content > List > Item 3: it would be number 4000, and Roman numerals end at 3999.")]
    [InlineData(NumberFormat.UpperLetters, 5000, "Page 1 > Content > List > Item 1: it would be number 5000, and letters end at 3999.")]
    [InlineData(NumberFormat.Decimal, int.MaxValue - 1, "Page 1 > Content > List > Item 3: it would be number 2147483648, and numbers end at 2147483647.")]
    public void ANumberPastTheLastIsRefused(NumberFormat format, int start, string message)
    {
        var error = Assert.Throws<LayoutException>(() => Generate(list => Blocks(list.Numbered(format, start), (100, 50), (100, 50), (100, 50))));

        Assert.Equal(message, error.Message);
    }

    private static PageContext Page => new(1, 1, isRenderPass: true);

    private static Element List(Action<ListBuilder> compose)
    {
        var root = new ContainerSlot();
        root.List(compose);
        return root.Build(new BuildContext(new TextStyle(), Fonts));
    }

    private static (Measurement Measurement, List<CanvasCall> Calls) Draw(Action<ListBuilder> compose) => ElementCanvas.Draw(List(compose), Space);

    private static RecordingCanvas Generate(Action<ListBuilder> compose)
    {
        var canvas = new RecordingCanvas();
        LayoutEngine.Generate([new PageSet(595, 842, new Margins(50, 50, 50, 50), null, null, List(compose), null)], canvas);
        return canvas;
    }

    private static void Put(IContainer container, Element element) => ContainerSlot.Of(container).Set(new ElementNode(element));

    private static void Blocks(ListBuilder list, params (double Width, double Height)[] sizes)
    {
        foreach (var (width, height) in sizes)
        {
            Put(list.Item(), new FixedBlock("Block", width, height, Blue));
        }
    }

    private static List<CanvasCall> Boxes(IEnumerable<CanvasCall> calls) => [.. calls.Where(call => call.Kind == "Rectangle")];

    // The markers, which are the only one-line texts without a space here, in the order they are drawn.
    private static List<(string Text, double Left, double Right, double Top)> Markers(IEnumerable<CanvasCall> calls) =>
    [
        .. calls.Where(call => call.Kind == "TextLine")
            .Select(call => (call.Layout!.Source.Text, call.X, call.X + call.Layout.Lines[call.LineIndex].Width, call.Y)),
    ];
}
