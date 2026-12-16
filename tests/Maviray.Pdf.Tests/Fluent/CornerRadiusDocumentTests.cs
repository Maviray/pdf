using System.IO.Compression;
using Maviray.Pdf.Fluent.Nodes;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Rounded borders and backgrounds, and the clip, in documents (spec DC-01; P3.19 plan, Task 2). The page is 600 x 800
// with 50 pt margins, and the card is a Column item of 200 x 100 at (50, 50). Pages are rendered at 144 dpi in PDFium
// and in poppler, so a point (x, y) is pixel (2x, 2y). White is every channel at 250 or more, and a colour every
// channel within 10 of its value.
public sealed class CornerRadiusDocumentTests
{
    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();
    private static readonly Color Red = Color.FromHex("#CC0000");
    private static readonly Color Blue = Color.FromHex("#0000CC");
    private static readonly (int R, int G, int B) White = (255, 255, 255);
    private static readonly (int R, int G, int B) RedPixel = (204, 0, 0);
    private static readonly (int R, int G, int B) BluePixel = (0, 0, 204);

    // The corner's arc is centred at (70, 70), so (51, 51) lies 27 pt from it, outside.
    [Fact]
    public void ARoundedBackgroundLeavesItsCornersEmpty()
    {
        var path = Save(column => Card(column).CornerRadius(20).Background(Red));

        AssertPixels(path, 1, (51, 51, White), (150, 52, RedPixel), (150, 100, RedPixel));
    }

    [Fact]
    public void ARadiusOf0WritesNothing() =>
        Assert.Equal(
            Sample(column => Card(column).Background(Red)).ToBytes(),
            Sample(column => Card(column).CornerRadius(0).Background(Red)).ToBytes());

    // The child's box starts at (60, 60), with corners of 10 about (70, 70).
    [Fact]
    public void ARoundedBorderFollowsItsChildsCorner()
    {
        var path = Save(column => Card(column).CornerRadius(20).Border(10, Blue).Background(Red));

        AssertPixels(path, 1, (52, 52, White), (61, 61, BluePixel), (55, 100, BluePixel), (68, 68, RedPixel));
    }

    // With no top band, the child's top-left corner is 10 across and 20 down, so the left band narrows to nothing.
    [Fact]
    public void ABandOfNoWidthTapersAtTheCorner()
    {
        var path = Save(column => Card(column).CornerRadius(20).BorderLeft(10, Blue).Background(Red));

        AssertPixels(path, 1, (55, 100, BluePixel), (60, 55, BluePixel), (100, 52, RedPixel));
    }

    [Fact]
    public void TheChainsEndClipsItsContent()
    {
        var path = Save(column => Card(column).CornerRadius(20).Background(Color.White).Padding(0).Background(Red));

        AssertPixels(path, 1, (51, 51, White), (150, 100, RedPixel));
    }

    [Fact]
    public void WithNoChainTheContentIsClipped()
    {
        var path = Save(column => Card(column).CornerRadius(20).Padding(0).Background(Red));

        AssertPixels(path, 1, (51, 51, White), (150, 100, RedPixel));
    }

    // An annotation can't be clipped, so the link covers the card's whole box (DC-01).
    [Fact]
    public void ALinkInAClippedCornerStaysClickable()
    {
        var path = Save(column => Card(column).CornerRadius(20).Background(Color.White).Hyperlink("https://example.com/").Background(Red));

        var link = Assert.Single(PdfNavigation.Links(path));
        Assert.Equal(50, link.Left, 0.5);
        Assert.Equal(650, link.Bottom, 0.5);
        Assert.Equal(250, link.Right, 0.5);
        Assert.Equal(750, link.Top, 0.5);
    }

    // Review Focus 1: 800 pt of items, so page 1 holds 700 and page 2 the last 100, each part rounded at all four corners.
    [Fact]
    public void ARoundedBoxThatSplitsIsRoundedOnEveryPart()
    {
        var path = Save(column => column.Item().CornerRadius(20).Background(Red).Column(items =>
        {
            for (var i = 0; i < 40; i++)
            {
                items.Item().Height(20);
            }
        }));

        AssertPixels(path, 1, (51, 51, White), (51, 749, White), (100, 700, RedPixel));
        AssertPixels(path, 2, (51, 51, White), (51, 149, White), (100, 100, RedPixel));
    }

    // Review Focus 2: in 200 x 40 the radius becomes 20, so the ends are half circles about (70, 70), and the child's
    // corners are 16.
    [Fact]
    public void RadiiLargerThanTheBoxMakeAPill()
    {
        var path = Save(column => column.Item().Width(200).Height(40).CornerRadius(1000).Border(4, Blue).Background(Red));

        AssertPixels(path, 1, (52, 52, White), (52, 70, BluePixel), (56, 70, RedPixel));
    }

    [Fact]
    public void TheRadiusIsChecked()
    {
        Assert.Equal("radius", Refused(root => root.CornerRadius(-1)));
        Assert.Equal("radius", Refused(root => root.CornerRadius(double.NaN)));
        Assert.Equal("radius", Refused(root => root.CornerRadius(double.PositiveInfinity)));
        Assert.Equal("radius", Refused(root => root.CornerRadius(3.5E+38)));
        Assert.Equal("unit", Refused(root => root.CornerRadius(8, (Unit)99)));

        Assert.NotNull(new ContainerSlot().CornerRadius(2, Unit.Millimetre));
    }

    private static string Refused(Action<IContainer> call) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => call(new ContainerSlot())).ParamName!;

    private static void AssertPixels(string path, int page, params (double X, double Y, (int R, int G, int B) Color)[] samples)
    {
        (string Name, PpmImage Render)[] renders =
        [
            ("PDFium", Pdfium.RenderPage(path, page, Renders.Resolution)),
            ("poppler", Poppler.RenderPage(path, page, Renders.Resolution)),
        ];
        foreach (var (name, render) in renders)
        {
            foreach (var (x, y, expected) in samples)
            {
                var (r, g, b) = render.GetPixel((int)(2 * x), (int)(2 * y));
                var matches = expected == White
                    ? r >= 250 && g >= 250 && b >= 250
                    : Math.Abs(r - expected.R) <= 10 && Math.Abs(g - expected.G) <= 10 && Math.Abs(b - expected.B) <= 10;
                Assert.True(matches, $"In {name}'s render of page {page}, ({x}, {y}) is ({r}, {g}, {b}), not {expected}.");
            }
        }
    }

    private static IContainer Card(ColumnBuilder column) => column.Item().Width(200).Height(100);

    private static string Save(Action<ColumnBuilder> compose, [System.Runtime.CompilerServices.CallerMemberName] string name = "")
    {
        var path = GeneratedFiles.Save(Sample(compose).ToBytes(), name: name);
        Qpdf.Check(path);
        return path;
    }

    private static Document Sample(Action<ColumnBuilder> compose) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Deterministic().Compression(CompressionLevel.NoCompression));
        document.Page(page =>
        {
            page.Size(600, 800).Margin(50);
            page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10));
            page.Content().Column(compose);
        });
    });
}
