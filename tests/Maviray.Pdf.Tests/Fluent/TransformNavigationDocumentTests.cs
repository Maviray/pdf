using System.IO.Compression;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Links, places and bookmarks through nested transforms (spec TR-01 to TR-06; P3.18 plan, Task 6). The page is 600 x 800
// with 50 pt margins, and the box is a Column item of 100 x 40 at (50, 50). Areas and tops are compared within 0.5 pt
// (RG-02).
public sealed class TransformNavigationDocumentTests
{
    private const string Address = "https://example.com/";
    private const string Outer = "https://example.com/outer";
    private const string Inner = "https://example.com/inner";

    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();
    private static readonly Color Red = Color.FromHex("#CC0000");

    // The box turned 30 degrees about its centre, as TransformDocumentTests works it out: its corners, and their
    // bounding box.
    private static readonly (double Left, double Bottom, double Right, double Top) TurnedBox = (46.6987, 687.6795, 153.3013, 772.3205);
    private static readonly double[] TurnedCorners = [46.6987, 737.6795, 133.3013, 687.6795, 153.3013, 722.3205, 66.6987, 772.3205];

    [Theory]
    [InlineData("RotateScale")]
    [InlineData("TranslateRotate")]
    [InlineData("TurnFlipRotate")]
    [InlineData("ScaleTurn")]
    [InlineData("Flip")]
    [InlineData("HalfTurn")]
    public void ALinkThroughNestedTransformsCoversItsDrawing(string nesting)
    {
        var path = Save(column => Small(Nest(Box(column), nesting).Hyperlink(Address)), $"Link-{nesting}");

        var fill = Assert.Single(Pdfium.Objects(path, 1), item => item.Kind == "path");
        var link = Assert.Single(PdfNavigation.Links(path));
        AssertBox((fill.Left, fill.Bottom, fill.Right, fill.Top), (link.Left, link.Bottom, link.Right, link.Top));
        if (link.QuadPoints is { } points)
        {
            var xs = points.Where((_, i) => i % 2 == 0).ToList();
            var ys = points.Where((_, i) => i % 2 == 1).ToList();
            AssertBox((xs.Min(), ys.Min(), xs.Max(), ys.Max()), (link.Left, link.Bottom, link.Right, link.Top));
        }
    }

    // The top is the highest point of the element's box, after the transforms (spec TR-01, amended in the P3.18
    // review), so a destination or bookmark leads to the top of what is drawn, flipped or turned too. The heading has
    // its own box, 40 pt lower: chained with the section, its bookmark would lead to the section's name.
    [Theory]
    [InlineData("RotateScale")]
    [InlineData("TranslateRotate")]
    [InlineData("TurnFlipRotate")]
    [InlineData("ScaleTurn")]
    [InlineData("Flip")]
    [InlineData("HalfTurn")]
    public void ASectionAndAHeadingThroughNestedTransformsLeadToTheirTops(string nesting)
    {
        var path = Save(
            column =>
            {
                Small(Nest(Box(column), nesting).Section("s"));
                Small(Nest(Box(column), nesting).Heading("H"));
            },
            $"Top-{nesting}");

        var fills = Pdfium.Objects(path, 1).Where(item => item.Kind == "path").ToList();
        Assert.Equal(2, fills.Count);
        Assert.Equal(fills[0].Top, Assert.Single(PdfNavigation.Destinations(path)).Top, 0.5);
        Assert.Equal(fills[1].Top, Assert.Single(PdfNavigation.Outline(path)).Top, 0.5);
    }

    // Review Focus 4: the outer link's Flush passes the inner link on with its rotation, so it keeps its quadrilateral,
    // and the outer link covers the rotated box upright.
    [Fact]
    public void ALinkInARotationInsideALinkKeepsItsQuad()
    {
        var path = Save(column => Fill(column.Item().Hyperlink(Outer).Width(100).Height(40).Rotate(30).Hyperlink(Inner)));

        var links = PdfNavigation.Links(path);
        Assert.Equal(2, links.Count);
        Assert.Equal((Outer, Inner), (links[0].Uri, links[1].Uri));
        AssertBox(TurnedBox, (links[0].Left, links[0].Bottom, links[0].Right, links[0].Top));
        Assert.Null(links[0].QuadPoints);
        AssertBox(TurnedBox, (links[1].Left, links[1].Bottom, links[1].Right, links[1].Top));
        Assert.NotNull(links[1].QuadPoints);
        Assert.Equal(TurnedCorners, links[1].QuadPoints, (expected, actual) => Math.Abs(expected - actual) <= 0.5);
    }

    // Review Focus 5: a heading without a section is placed by PlaceCanvas, which turns its top edge as PdfCanvas does.
    [Fact]
    public void AContentsEntryLeadsToATurnedHeading()
    {
        var path = Save(column =>
        {
            column.Item().TableOfContents();
            column.Item().PageBreak();
            Fill(Box(column).Rotate(30).Heading("Turned"));
        });

        var link = Assert.Single(PdfNavigation.Links(path));
        Assert.Equal((1, null, 2), (link.Page, link.Dest, link.DestPage));
        Assert.Equal(772.3205, link.DestTop!.Value, 0.5);
        Assert.Equal(Assert.Single(PdfNavigation.Outline(path)).Top, link.DestTop!.Value, 0.001);
    }

    // A flipped heading's top edge is drawn at the bottom of its box, and the entry leads to the top of what is drawn
    // (P3.18 review, Important 1).
    [Fact]
    public void AContentsEntryLeadsToTheTopOfAFlippedHeading()
    {
        var path = Save(column =>
        {
            column.Item().TableOfContents();
            column.Item().PageBreak();
            Fill(Box(column).FlipVertical().Heading("Flipped"));
        });

        var link = Assert.Single(PdfNavigation.Links(path));
        Assert.Equal(2, link.DestPage);
        Assert.Equal(750, link.DestTop!.Value, 0.5);
        Assert.Equal(Assert.Single(PdfNavigation.Outline(path)).Top, link.DestTop!.Value, 0.001);
    }

    // The link's bounds hold the heading with its flip, and pass its box on.
    [Fact]
    public void AFlippedHeadingInsideALinkLeadsToItsTop()
    {
        var path = Save(column => Fill(Box(column).Hyperlink(Address).FlipVertical().Heading("Flipped")));

        Assert.Equal(750, Assert.Single(PdfNavigation.Outline(path)).Top, 0.5);
    }

    [Fact]
    public void APageNumberOfASectionInATransformIsItsPage()
    {
        var path = Save(column =>
        {
            column.Item().Text(text =>
            {
                text.Span("See page ");
                text.PageNumberOf("turned");
            });
            column.Item().PageBreak();
            Fill(Box(column).Rotate(30).Section("turned"));
        });

        Assert.Contains("See page 2", Poppler.ExtractText(path).Split('\f')[0], StringComparison.Ordinal);
    }

    // The nestings, outermost first. ScaleTurn's turned space is 80 x 50, so the 40 x 20 fill fits.
    private static IContainer Nest(IContainer container, string nesting) => nesting switch
    {
        "RotateScale" => container.Rotate(30).Scale(2),
        "TranslateRotate" => container.Translate(10, 5).Rotate(-45),
        "TurnFlipRotate" => container.TurnLeft().FlipHorizontal().Rotate(20),
        "ScaleTurn" => container.Scale(2, 0.5).TurnRight(),
        "Flip" => container.FlipVertical(),
        "HalfTurn" => container.Rotate(180),
        _ => throw new ArgumentOutOfRangeException(nameof(nesting), nesting, "No such nesting."),
    };

    private static IContainer Box(ColumnBuilder column) => column.Item().Width(100).Height(40);

    private static void Fill(IContainer container) => container.Background(Red).Height(40);

    private static void Small(IContainer container) => container.Width(40).Background(Red).Height(20);

    private static void AssertBox(
        (double Left, double Bottom, double Right, double Top) expected,
        (double Left, double Bottom, double Right, double Top) actual)
    {
        Assert.Equal(expected.Left, actual.Left, 0.5);
        Assert.Equal(expected.Bottom, actual.Bottom, 0.5);
        Assert.Equal(expected.Right, actual.Right, 0.5);
        Assert.Equal(expected.Top, actual.Top, 0.5);
    }

    // A theory's case names its own file, short enough for Windows' 260-character paths.
    private static string Save(Action<ColumnBuilder> compose, [System.Runtime.CompilerServices.CallerMemberName] string name = "") =>
        GeneratedFiles.Save(Sample(compose).ToBytes(), name: name);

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
