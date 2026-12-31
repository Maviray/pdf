using Maviray.Pdf.Fluent.Nodes;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Elements;

namespace Maviray.Pdf.Tests.Fluent;

// The List call and its settings (spec LS-01), with the checks at each call.
public sealed class ListBuilderTests
{
    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    [Fact]
    public void SettingsHoldWhereverTheyAreCalled()
    {
        var before = Calls(list => Items(list.Numbered(start: 5).Spacing(7).Indent(30).MarkerStyle(style => style.Bold())));
        var after = Calls(list => Items(list).Numbered(start: 5).Spacing(7).Indent(30).MarkerStyle(style => style.Bold()));

        Assert.Equal(["5.", "one", "6.", "two"], before.Select(Text));
        Assert.Equal(before.Select(call => (Text(call), call.X, call.Y)), after.Select(call => (Text(call), call.X, call.Y)));
    }

    [Fact]
    public void ALaterCallReplacesAnEarlierOne()
    {
        Assert.Equal(["-", "one", "-", "two"], Calls(list => Items(list.Numbered().Bullet("-"))).Select(Text));
        Assert.Equal(
            ["1.", "one", "2.", "two"],
            Calls(list => Items(list.Bullet("-").Numbered(NumberFormat.LowerRoman, 4).Numbered())).Select(Text));
    }

    [Fact]
    public void LengthsTakeAUnit()
    {
        var points = Calls(list => Items(list.Spacing(72).Indent(36)));
        var inches = Calls(list => Items(list.Spacing(1, Unit.Inch).Indent(0.5, Unit.Inch)));

        Assert.Equal(points.Select(call => (call.X, call.Y)), inches.Select(call => (call.X, call.Y)));
        Assert.Equal(36, points[1].X);
    }

    [Fact]
    public void OnlyTheMarkersTakeTheirStyle()
    {
        var calls = Calls(list => Items(list.MarkerStyle(style => style.FontColor(Color.FromHex("#AA0000")))));

        var colours = calls.Select(call => Assert.Single(call.Paints!).Text).ToList();
        Assert.Equal(colours[0], colours[2]);
        Assert.Equal(colours[1], colours[3]);
        Assert.NotEqual(colours[0], colours[1]);
    }

    [Fact]
    public void ItNeedsItsCompose() =>
        Assert.Equal("compose", Assert.Throws<ArgumentNullException>(() => new ContainerSlot().List(null!)).ParamName);

    [Fact]
    public void AListIsItsContainersOnlyContent()
    {
        var slot = new ContainerSlot();
        slot.List(_ => { });

        Assert.Throws<InvalidOperationException>(() => slot.List(_ => { }));
    }

    [Fact]
    public void BadSettingsAreRefusedAtTheCall() => new ContainerSlot().List(list =>
    {
        Assert.Equal("marker", Assert.Throws<ArgumentNullException>(() => list.Bullet(null!)).ParamName);
        Assert.Equal("marker", Assert.Throws<ArgumentException>(() => list.Bullet("")).ParamName);
        Assert.Equal("marker", Assert.Throws<ArgumentException>(() => list.Bullet(" ")).ParamName);
        Assert.Equal("format", Assert.Throws<ArgumentOutOfRangeException>(() => list.Numbered((NumberFormat)9)).ParamName);
        Assert.Equal("start", Assert.Throws<ArgumentOutOfRangeException>(() => list.Numbered(start: 0)).ParamName);
        Assert.Equal("style", Assert.Throws<ArgumentNullException>(() => list.MarkerStyle(null!)).ParamName);
        Assert.Equal("style", Assert.Throws<ArgumentException>(() => list.MarkerStyle(_ => null!)).ParamName);
        foreach (var length in new[] { -1, double.NaN, double.PositiveInfinity })
        {
            Assert.Equal("spacing", Assert.Throws<ArgumentOutOfRangeException>(() => list.Spacing(length)).ParamName);
            Assert.Equal("indent", Assert.Throws<ArgumentOutOfRangeException>(() => list.Indent(length)).ParamName);
        }

        Assert.Equal("unit", Assert.Throws<ArgumentOutOfRangeException>(() => list.Spacing(1, (Unit)9)).ParamName);
        Assert.Equal("unit", Assert.Throws<ArgumentOutOfRangeException>(() => list.Indent(1, (Unit)9)).ParamName);
    });

    private static ListBuilder Items(ListBuilder list)
    {
        list.Item().Text("one");
        list.Item().Text("two");
        return list;
    }

    private static List<CanvasCall> Calls(Action<ListBuilder> compose)
    {
        var root = new ContainerSlot();
        root.List(compose);
        return ElementCanvas.Draw(root.Build(new BuildContext(new TextStyle(), Fonts)), new Size(495, 742)).Calls;
    }

    private static string Text(CanvasCall call) => call.Layout!.Source.Text;
}
