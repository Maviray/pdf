using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Maviray.Pdf.Fluent.Nodes;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Transformations in documents (spec TR-01 to TR-06, NA-01; P3.18 plan, rulings 7 and 14). The page is 600 x 800 with
// 50 pt margins, and the box is a Column item of 100 x 40 at (50, 50). Matrices are read from the uncompressed content,
// within 0.001, and areas and tops within 0.5 pt (RG-02).
public sealed class TransformDocumentTests
{
    private const string Address = "https://example.com/";

    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();
    private static readonly Color Red = Color.FromHex("#CC0000");
    private static readonly Regex Matrix = new(@"q\n(\S+) (\S+) (\S+) (\S+) (\S+) (\S+) cm\n", RegexOptions.CultureInvariant);

    // The box turned 30 degrees about its centre, worked out by hand: its corners land at (46.6987, 737.6795),
    // (133.3013, 687.6795), (153.3013, 722.3205) and (66.6987, 772.3205), and this is their bounding box.
    private static readonly (double Left, double Bottom, double Right, double Top) TurnedBox = (46.6987, 687.6795, 153.3013, 772.3205);

    [Fact]
    public void ARotationIsOneMatrixAboutTheBoxsCentre()
    {
        var path = Save(column => Fill(Box(column).Rotate(30)));

        AssertMatrix([0.866, -0.5, 0.5, 0.866, -351.6025, 147.8015], Assert.Single(Matrices(Content(path))));
        var fill = Assert.Single(Pdfium.Objects(path, 1), item => item.Kind == "path");
        AssertBox(TurnedBox, (fill.Left, fill.Bottom, fill.Right, fill.Top));
    }

    [Fact]
    public void IdentitiesWriteNoMatrix()
    {
        var path = Save(column =>
        {
            Fill(Box(column).Rotate(0));
            Fill(Box(column).Rotate(360));
            Fill(Box(column).Translate(0, 0));
        });

        Assert.DoesNotContain(" cm\n", Content(path), StringComparison.Ordinal);
    }

    [Fact]
    public void ALinkInARotationIsClickableWhereItIsDrawn()
    {
        var path = Save(column => Fill(Box(column).Rotate(30).Hyperlink(Address)));

        var link = Assert.Single(PdfNavigation.Links(path));
        AssertBox(TurnedBox, (link.Left, link.Bottom, link.Right, link.Top));
        Assert.NotNull(link.QuadPoints);
        double[] corners = [46.6987, 737.6795, 133.3013, 687.6795, 153.3013, 722.3205, 66.6987, 772.3205];
        Assert.Equal(corners, link.QuadPoints, (expected, actual) => Math.Abs(expected - actual) <= 0.5);
    }

    // The link's bounds count the turned box, so its upright rectangle covers what is drawn.
    [Fact]
    public void ALinkAroundARotationCoversWhatIsDrawn()
    {
        var path = Save(column => Fill(Box(column).Hyperlink(Address).Rotate(30)));

        var link = Assert.Single(PdfNavigation.Links(path));
        AssertBox(TurnedBox, (link.Left, link.Bottom, link.Right, link.Top));
        Assert.Null(link.QuadPoints);
    }

    [Fact]
    public void AHeadingInARotationIsBookmarkedAtItsTurnedTop()
    {
        var path = Save(column => Fill(Box(column).Rotate(30).Heading("Turned")));

        Assert.Equal(772.3205, Assert.Single(PdfNavigation.Outline(path)).Top, 0.5);
    }

    [Fact]
    public void ASectionInARotationIsPlacedAtItsTurnedTop()
    {
        var path = Save(column => Fill(Box(column).Rotate(30).Section("turned")));

        Assert.Equal(772.3205, Assert.Single(PdfNavigation.Destinations(path)).Top, 0.5);
    }

    // Each box holds a 20 pt wide fill at its left: mirrored left to right it stands at the box's right, mirrored top to
    // bottom it stays, as it fills the box's height, and moved it shifts 10 right and 5 down.
    [Fact]
    public void TheFlipsAndTheMoveDrawWhereTheyShould()
    {
        var path = Save(column =>
        {
            Narrow(Box(column).FlipHorizontal());
            Narrow(Box(column).FlipVertical());
            Narrow(Box(column).Translate(10, 5));
        });

        var fills = Pdfium.Objects(path, 1).Where(item => item.Kind == "path").ToList();
        Assert.Equal(3, fills.Count);
        AssertBox((130, 710, 150, 750), (fills[0].Left, fills[0].Bottom, fills[0].Right, fills[0].Top));
        AssertBox((50, 670, 70, 710), (fills[1].Left, fills[1].Bottom, fills[1].Right, fills[1].Top));
        AssertBox((60, 625, 80, 665), (fills[2].Left, fills[2].Bottom, fills[2].Right, fills[2].Top));
    }

    // Review Focus 1: a linked span's area goes through TextElement, not a link element, and is turned with the text.
    [Fact]
    public void AHyperlinkSpanInRotatedTextIsClickableOnItsTurnedArea()
    {
        var path = Save(column => Box(column).Rotate(30).Text(text => text.Span("link").Hyperlink(Address)));

        var link = Assert.Single(PdfNavigation.Links(path));
        var points = link.QuadPoints;
        Assert.NotNull(points);
        Assert.Equal(8, points.Count);
        var xs = points.Where((_, i) => i % 2 == 0).ToList();
        var ys = points.Where((_, i) => i % 2 == 1).ToList();
        AssertBox((xs.Min(), ys.Min(), xs.Max(), ys.Max()), (link.Left, link.Bottom, link.Right, link.Top));
    }

    // Review Focus 2: each page's part turns about its own box. After the 100 pt item, page 1 has 600 pt left, at y 150,
    // for 30 of the 60 items, and page 2 draws the other 30, 600 pt at y 50. A half turn about (300, 450) and about
    // (300, 350), on an 800 pt page, is -1 0 0 -1 600 700 and -1 0 0 -1 600 900 in PDF space.
    [Fact]
    public void ARotatedBlockThatSplitsTurnsEachPartAboutItsOwnBox()
    {
        var path = Save(column =>
        {
            column.Item().Height(100);
            column.Item().Rotate(180).Column(inner =>
            {
                for (var i = 0; i < 60; i++)
                {
                    inner.Item().Height(20).Background(Red);
                }
            });
        });

        var matrices = Matrices(Content(path));
        Assert.Equal(2, matrices.Count);
        AssertMatrix([-1, 0, 0, -1, 600, 700], matrices[0]);
        AssertMatrix([-1, 0, 0, -1, 600, 900], matrices[1]);
    }

    // A quarter turn left about the item's top left, (50, 50), maps canvas x to y in PDF space: 0 1 -1 0 with its e at
    // the page height, 800. A turn right is its mirror image: 0 -1 1 0.
    [Fact]
    public void ATurnLeftIsAQuarterMatrix()
    {
        var left = Save(column => column.Item().TurnLeft().Text("Upward"));
        var right = Save(column => column.Item().TurnRight().Text("Downward"), name: nameof(ATurnLeftIsAQuarterMatrix) + "-Right");

        // The turned box is as tall as the word is long, which poppler reads along the turned baseline; turned right, the
        // box's 500 pt width alone places it (P3.18 review, minor 5).
        var matrix = Assert.Single(Matrices(Content(left)));
        var word = Assert.Single(Poppler.Words(left, 1));
        AssertMatrix([0, 1, -1, 0, 800], matrix[..5]);
        Assert.Equal(700 - (word.YMax - word.YMin), matrix[5], 0.5);
        AssertMatrix([0, -1, 1, 0, -200, 800], Assert.Single(Matrices(Content(right))));
    }

    // The 60 x 20 link, turned, is 20 wide and 60 tall, and still upright. The fill is held to 60 x 20 inside the link,
    // as a background stretches to its space, and a turn draws its content in the item's box turned, 60 x 500.
    [Fact]
    public void ALinkInATurnIsStillARectangle()
    {
        var path = Save(column => column.Item().TurnLeft().Hyperlink(Address).Width(60).Height(20).Background(Red));

        var link = Assert.Single(PdfNavigation.Links(path));
        Assert.Null(link.QuadPoints);
        Assert.Equal(20, link.Right - link.Left, 0.5);
        Assert.Equal(60, link.Top - link.Bottom, 0.5);
    }

    // Turned, the 600 pt tall content needs 600 pt of width, and the page gives 500.
    [Fact]
    public void ContentTooLargeForAnyTurnThrows()
    {
        var error = Assert.Throws<LayoutException>(() => SavePage(content => content.TurnLeft().Height(600)));

        Assert.Equal("Page 1 > Content > TurnLeft: it can never fit. The space is 500 \u00D7 700 pt.", error.Message);
    }

    [Fact]
    public void ContentThatWouldSplitInATurnThrows()
    {
        var error = Assert.Throws<LayoutException>(() => SavePage(content => content.TurnLeft().Column(column =>
        {
            for (var i = 0; i < 100; i++)
            {
                column.Item().Height(10);
            }
        })));

        Assert.Equal(
            "Page 1 > Content > TurnLeft: a turned element is kept on one page, and its content doesn't fit in the space.",
            error.Message);
    }

    // Review Focus 3: turned, the 30 x 10 inline element stands 10 wide in its line; rotated, it keeps its upright box, 30
    // wide, so the word after it starts 20 pt further right.
    [Fact]
    public void ATurnedInlineElementTakesItsTurnedSize()
    {
        var path = Save(column =>
        {
            column.Item().Text(text =>
            {
                text.Inline().TurnLeft().Width(30).Height(10);
                text.Span("after");
            });
            column.Item().Text(text =>
            {
                text.Inline().Rotate(90).Width(30).Height(10);
                text.Span("after");
            });
        });

        var words = Poppler.Words(path, 1).Where(word => word.Text == "after").ToList();
        Assert.Equal(2, words.Count);
        Assert.Equal(20, words[1].XMin - words[0].XMin, 0.5);
    }

    // Doubled across and halved down about the item's top left, (50, 50), on an 800 pt page: 2 0 0 0.5 -50 375.
    [Fact]
    public void AScaleIsOneMatrix()
    {
        var path = Save(column => column.Item().Scale(2, 0.5).Width(50).Background(Red).Height(80));

        AssertMatrix([2, 0, 0, 0.5, -50, 375], Assert.Single(Matrices(Content(path))));
    }

    // At half size the table is laid out in 1000 x 1400 pt: 70 rows of 20 pt on page 1, and the other 30 on page 2.
    [Fact]
    public void AScaledTableSplitsAcrossPages()
    {
        var path = SavePage(content => content.Scale(0.5).Table(table =>
        {
            table.Columns(columns => columns.Flex());
            for (var row = 1; row <= 100; row++)
            {
                table.Cell().Height(20).Text(row.ToString(CultureInfo.InvariantCulture));
            }
        }));

        var pages = Poppler.ExtractText(path).Split('\f');
        Assert.Equal("2", Poppler.Info(path)["Pages"]);
        Assert.Equal(Enumerable.Range(1, 70), Numbers(pages[0]));
        Assert.Equal(Enumerable.Range(71, 30), Numbers(pages[1]));
    }

    [Fact]
    public void ScaleOneAndAShrinkThatFitsWriteNoMatrix()
    {
        var path = Save(column =>
        {
            column.Item().Scale(1).Height(10);
            column.Item().ShrinkToFit().Height(10);
        });

        Assert.DoesNotContain(" cm\n", Content(path), StringComparison.Ordinal);
    }

    // 50 pt are left under the first item, so the 100 x 100 box is drawn at half size there.
    [Fact]
    public void AShrinkNearThePageFootIsDrawnSmall()
    {
        var path = Save(column =>
        {
            column.Item().Height(650);
            column.Item().ShrinkToFit().Width(100).Background(Red).Height(100);
        });

        Assert.Equal("1", Poppler.Info(path)["Pages"]);
        AssertMatrix([0.5, 0, 0, 0.5], Assert.Single(Matrices(Content(path)))[..4]);
    }

    // 0.05 pt are left, too little even at 1/1024, so the box moves to page 2, where it fits at full size.
    [Fact]
    public void AShrinkThatFitsNowhereOnThisPageMovesOn()
    {
        var path = Save(column =>
        {
            column.Item().Height(699.95);
            column.Item().ShrinkToFit().Width(100).Background(Red).Height(100);
        });

        Assert.Equal("2", Poppler.Info(path)["Pages"]);
        Assert.Empty(Matrices(Content(path)));
    }

    // A page break inside can't fit in full at any scale.
    [Fact]
    public void AShrinkThatNeverFitsThrows()
    {
        var error = Assert.Throws<LayoutException>(() => SavePage(content => content.ShrinkToFit().Column(column =>
        {
            column.Item().Height(10);
            column.Item().PageBreak();
            column.Item().Height(10);
        })));

        Assert.Equal("Page 1 > Content > ShrinkToFit: it doesn't fit in full even at the smallest scale, 1/1024.", error.Message);
    }

    // The shrink's reason reaches the error through the turn (P3.18 review, minor 1).
    [Fact]
    public void AShrinkThatNeverFitsInATurnSaysWhy()
    {
        var error = Assert.Throws<LayoutException>(() => SavePage(content => content.TurnLeft().ShrinkToFit().Column(column =>
        {
            column.Item().Height(10);
            column.Item().PageBreak();
            column.Item().Height(10);
        })));

        Assert.Equal("Page 1 > Content > TurnLeft > ShrinkToFit: it doesn't fit in full even at the smallest scale, 1/1024.", error.Message);
    }

    [Fact]
    public void TheFactorsAreChecked()
    {
        Assert.Equal("factor", Refused(root => root.Scale(0)));
        Assert.Equal("factor", Refused(root => root.Scale(-1)));
        Assert.Equal("factor", Refused(root => root.Scale(double.NaN)));
        Assert.Equal("y", Refused(root => root.Scale(1, 0)));
        Assert.Equal("x", Refused(root => root.Scale(double.PositiveInfinity, 1)));

        // Below 0.0001 a factor rounds to 0 in the content, and above 10,000 it makes matrices and sizes past any use
        // (P3.18 review, minors 2 and 3).
        Assert.Equal("factor", Refused(root => root.Scale(0.00009)));
        Assert.Equal("factor", Refused(root => root.Scale(10_001)));
        Assert.Equal("factor", Refused(root => root.Scale(1e39)));
        Assert.Equal("y", Refused(root => root.Scale(1, 0.00001)));
        Assert.NotNull(new ContainerSlot().Scale(0.0001));
        Assert.NotNull(new ContainerSlot().Scale(10_000, 0.0001));
    }

    // At 4, the 500 pt wide box is 125 pt tall, so the next item starts at y 175, 625 pt up an 800 pt page.
    [Fact]
    public void AnAspectBoxTakesTheColumnsWidth()
    {
        var path = Save(column =>
        {
            column.Item().AspectRatio(4);
            Square(column.Item());
        });

        var fill = Assert.Single(Pdfium.Objects(path, 1), item => item.Kind == "path");
        Assert.Equal(625, fill.Top, 0.5);
    }

    // An auto item is measured in an unbounded width, so the box takes its 50 pt height and is 100 pt wide.
    [Fact]
    public void AnAspectBoxInARowsAutoItemTakesItsHeight()
    {
        var path = SavePage(content => content.Row(row =>
        {
            row.Auto().Height(50).AspectRatio(2);
            Square(row.Auto());
        }));

        var fill = Assert.Single(Pdfium.Objects(path, 1), item => item.Kind == "path");
        Assert.Equal(150, fill.Left, 0.5);
    }

    // 100 pt are left under the first item, and the box needs 250.
    [Fact]
    public void AnAspectBoxMovesToTheNextPage()
    {
        var path = Save(column =>
        {
            column.Item().Height(600);
            column.Item().AspectRatio(2).Background(Red);
        });

        Assert.Equal("2", Poppler.Info(path)["Pages"]);
        Assert.DoesNotContain(Pdfium.Objects(path, 1), item => item.Kind == "path");
        var fill = Assert.Single(Pdfium.Objects(path, 2), item => item.Kind == "path");
        Assert.Equal(500, fill.Right - fill.Left, 0.5);
        Assert.Equal(250, fill.Top - fill.Bottom, 0.5);
    }

    [Fact]
    public void AnAspectBoxTooTallForAnyPageThrows()
    {
        var error = Assert.Throws<LayoutException>(() => SavePage(content => content.AspectRatio(0.5)));

        Assert.Equal(
            "Page 1 > Content > AspectRatio: it can never fit. The space is 500 \u00D7 700 pt, and it needs 500 \u00D7 1000 pt.",
            error.Message);
    }

    // TR-06's error, in a line: an inline element is measured first in an unbounded space (IE-01).
    [Fact]
    public void AnAspectBoxInATextLineNeedsAWidth()
    {
        var error = Assert.Throws<LayoutException>(() => SavePage(content => content.Text(text => text.Inline().AspectRatio(2))));
        var path = SavePage(content => content.Text(text => text.Inline().Width(20).AspectRatio(2)), name: nameof(AnAspectBoxInATextLineNeedsAWidth) + "-Width");

        Assert.Equal(
            "Page 1 > Content > Text > Inline 1 > AspectRatio: an aspect ratio needs a bounded width or a bounded height.",
            error.Message);
        Assert.True(File.Exists(path));
    }

    [Fact]
    public void TheRatioIsChecked()
    {
        Assert.Equal("ratio", Refused(root => root.AspectRatio(0)));
        Assert.Equal("ratio", Refused(root => root.AspectRatio(-1)));
        Assert.Equal("ratio", Refused(root => root.AspectRatio(double.NaN)));
        Assert.Equal("ratio", Refused(root => root.AspectRatio(double.PositiveInfinity)));

        // Past these bounds a box's size has hundreds of digits (P3.18 review, minor 4).
        Assert.Equal("ratio", Refused(root => root.AspectRatio(1e-300)));
        Assert.Equal("ratio", Refused(root => root.AspectRatio(10_001)));
        Assert.NotNull(new ContainerSlot().AspectRatio(0.0001));
        Assert.NotNull(new ContainerSlot().AspectRatio(10_000));
    }

    [Fact]
    public void TheArgumentsAreChecked()
    {
        Assert.Equal("degrees", Refused(root => root.Rotate(double.NaN)));
        Assert.Equal("degrees", Refused(root => root.Rotate(double.PositiveInfinity)));
        Assert.Equal("x", Refused(root => root.Translate(double.NaN, 0)));
        Assert.Equal("y", Refused(root => root.Translate(0, double.NegativeInfinity)));
        Assert.Equal("unit", Refused(root => root.Translate(0, 1, (Unit)99)));

        // An offset must be a PDF number in points: a larger one used to fail only when the file was written (P3.18
        // review, minor 2).
        Assert.Equal("x", Refused(root => root.Translate(1e39, 0)));
        Assert.Equal("y", Refused(root => root.Translate(0, -1e39)));
        Assert.Equal("x", Refused(root => root.Translate(1e307, 0, Unit.Millimetre)));

        Assert.NotNull(new ContainerSlot().Translate(-5, 2, Unit.Millimetre));
    }

    private static string Refused(Action<IContainer> call) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => call(new ContainerSlot())).ParamName!;

    private static IContainer Box(ColumnBuilder column) => column.Item().Width(100).Height(40);

    private static void Fill(IContainer container) => container.Background(Red).Height(40);

    private static void Narrow(IContainer container) => container.Width(20).Background(Red).Height(40);

    private static void Square(IContainer container) => container.Width(10).Background(Red).Height(10);

    private static void AssertMatrix(double[] expected, double[] actual) =>
        Assert.Equal(expected, actual, (e, a) => Math.Abs(e - a) <= 0.001);

    private static void AssertBox(
        (double Left, double Bottom, double Right, double Top) expected,
        (double Left, double Bottom, double Right, double Top) actual)
    {
        Assert.Equal(expected.Left, actual.Left, 0.5);
        Assert.Equal(expected.Bottom, actual.Bottom, 0.5);
        Assert.Equal(expected.Right, actual.Right, 0.5);
        Assert.Equal(expected.Top, actual.Top, 0.5);
    }

    /// <summary>Each <c>q</c> and <c>cm</c> of the content, in order, as its six numbers.</summary>
    private static List<double[]> Matrices(string content) =>
        Matrix.Matches(content).Select(match => match.Groups.Values.Skip(1).Select(group => Number(group.Value)).ToArray()).ToList();

    private static double Number(string text) => double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);

    private static List<int> Numbers(string text) =>
        text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(word => int.Parse(word, CultureInfo.InvariantCulture)).ToList();

    private static string Content(string path) => Encoding.Latin1.GetString(File.ReadAllBytes(path));

    private static string Save(Action<ColumnBuilder> compose, [System.Runtime.CompilerServices.CallerMemberName] string name = "") =>
        GeneratedFiles.Save(Sample(compose).ToBytes(), name: name);

    private static string SavePage(Action<IContainer> content, [System.Runtime.CompilerServices.CallerMemberName] string name = "") =>
        GeneratedFiles.Save(Page(content).ToBytes(), name: name);

    private static Document Sample(Action<ColumnBuilder> compose) => Page(content => content.Column(compose));

    private static Document Page(Action<IContainer> content) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Deterministic().Compression(CompressionLevel.NoCompression));
        document.Page(page =>
        {
            page.Size(600, 800).Margin(50);
            page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10));
            content(page.Content());
        });
    });
}
