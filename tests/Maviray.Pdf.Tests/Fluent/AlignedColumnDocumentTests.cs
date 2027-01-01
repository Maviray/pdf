using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Columns that are drawn as wide as what they show on a page, where the page ends inside them (#278). The page is A4
// with margins of 50, so 741.89 high inside, and a line of the text is 13.62 high.
public sealed class AlignedColumnDocumentTests
{
    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    public static TheoryData<string, string> PlacesAndBlocks()
    {
        var cases = new TheoryData<string, string>();
        foreach (var place in new[] { "centre", "right", "auto", "cell", "tall" })
        {
            foreach (var block in new[] { "row", "row with flex", "table", "inline", "wrap", "row in a cell", "row in columns", "row in a line" })
            {
                // Columns refuse the infinite width of an Auto item.
                if (place != "auto" || block != "row in columns")
                {
                    cases.Add(place, block);
                }
            }
        }

        return cases;
    }

    // Each block is wider than "Signed", and no line of it fits below.
    [Theory]
    [MemberData(nameof(PlacesAndBlocks))]
    public void ABlockThatDoesntFitBelowAShortTextMovesOn(string place, string block)
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().Height(721.89).Text("top");
            Place(place, column.Item(), inner =>
            {
                inner.Item().Text("Signed");
                Block(block, inner.Item());
            });
        }));

        Assert.Equal(["top", "Signed"], Words(path, 1));
        Assert.Equal(["Name", "Value"], Words(path, 2));
    }

    // At its own size the picture is higher than a page. Below "Signed" it is as wide as the word, and the row isn't.
    [Fact]
    public void ARowBelowAPictureThatIsLargerThanThePageMovesOn()
    {
        var picture = new TestPngBuilder(2000, 1000, 0, 8).Build();

        var path = Save(content => content.Row(row => row.Auto().Column(inner =>
        {
            inner.Item().Text("Signed");
            inner.Item().Image(picture);
            Row(inner.Item());
        })));

        Assert.Equal(["Signed"], Words(path, 1));
        Assert.Equal(["Name", "Value"], Words(path, 2));
    }

    [Theory]
    [InlineData("centre", "Align")]
    [InlineData("left", null)]
    public void ARowThatIsWiderThanThePageIsNamed(string place, string? path)
    {
        var error = Assert.Throws<LayoutException>(() => Save(content => content.Column(column =>
        {
            column.Item().Height(721.89).Text("top");
            var item = column.Item();
            (place == "centre" ? item.AlignCenter() : item).Column(inner =>
            {
                inner.Item().Text("Signed");
                WideRow(inner.Item());
            });
        })));

        Assert.Equal(
            $"Page 1 > Content > Column > Item 2 > {(path is null ? "" : path + " > ")}Column > Item 2 > Row: its fixed and auto items and spacing need 600 pt, and the space is 495.28 pt.",
            error.Message);
    }

    // The last row fits at an infinite width. The table keeps its first page's width, so on the next page the column is
    // narrower than the row, and an error is better than a document without it.
    [Fact]
    public void ARowThatNoLongerFitsItsColumnIsNotLeftOut()
    {
        var error = Assert.Throws<LayoutException>(() => Save(content => content.Column(column =>
        {
            column.Item().Row(row => row.Auto().Column(inner =>
            {
                inner.Item().Table(table =>
                {
                    table.Columns(columns => columns.Flex());
                    table.Cell().Column(cell =>
                    {
                        cell.Item().Text("short text");
                        cell.Item().PageBreak();
                        cell.Item().Text("after the break");
                    });
                });
                Row(inner.Item());
            }));
            column.Item().Text("next");
        })));

        Assert.StartsWith("Page 2 > Content > Column > Item 1 > Row > Auto 1 > Column > Item 2 > Row: its fixed", error.Message, StringComparison.Ordinal);
    }

    // The flexible item is as high as it is wide.
    [Fact]
    public void ARowInAHeaderThatIsTooWideBesideAPictureIsNamed()
    {
        var error = Assert.Throws<LayoutException>(() => Save(content => content.Text("text"), page => page.Header().Column(column =>
        {
            column.Item().Text("text");
            column.Item().Row(row =>
            {
                row.Fixed(600).Text("Name");
                row.Flex().AspectRatio(1).Text("Value");
            });
        })));

        Assert.Equal("Page 1 > Header > Column > Item 2 > Row: its fixed and auto items and spacing need 600 pt, and the space is 495.28 pt.", error.Message);
    }

    [Fact]
    public void ARowThatIsTooWideBelowAnItemIsNamed()
    {
        var inContent = Assert.Throws<LayoutException>(() => Save(TextAndWideRow));
        var inHeader = Assert.Throws<LayoutException>(() => Save(content => content.Text("text"), page => TextAndWideRow(page.Header())));

        Assert.Equal("Page 1 > Content > Column > Item 2 > Row: its fixed and auto items and spacing need 600 pt, and the space is 495.28 pt.", inContent.Message);
        Assert.Equal("Page 1 > Header > Column > Item 2 > Row: its fixed and auto items and spacing need 600 pt, and the space is 495.28 pt.", inHeader.Message);
    }

    [Fact]
    public void ARowThatIsTooWideAndLongerThanThePageIsNamedByItsWidth()
    {
        var first = Assert.Throws<LayoutException>(() => Save(content => content.Column(column => WideRow(column.Item(), item => item.Height(800)))));
        var split = Assert.Throws<LayoutException>(() => Save(content => content.Column(column =>
        {
            column.Item().Text("text");
            WideRow(column.Item(), item => item.Text(string.Join('\n', Enumerable.Range(1, 100))));
        })));

        Assert.Equal("Page 1 > Content > Column > Item 1 > Row: its fixed and auto items and spacing need 600 pt, and the space is 495.28 pt.", first.Message);
        Assert.Equal("Page 1 > Content > Column > Item 2 > Row: its fixed and auto items and spacing need 600 pt, and the space is 495.28 pt.", split.Message);
    }

    [Fact]
    public void AFontThatIsNotRegisteredIsNamedWhereItStands()
    {
        var error = Assert.Throws<LayoutException>(() => Save(content => content.Column(column =>
        {
            column.Item().Height(735).Text("top");
            column.Item().Text(text => text.Span("text").FontFamily("Nowhere"));
        })));

        Assert.StartsWith("Page 1 > Content > Column > Item 2 > Text: ", error.Message, StringComparison.Ordinal);
        Assert.Contains("'Nowhere'", error.Message, StringComparison.Ordinal);
    }

    private static void TextAndWideRow(IContainer container) => container.Column(column =>
    {
        column.Item().Text("text");
        WideRow(column.Item());
    });

    private static void WideRow(IContainer container) => WideRow(container, item => item.Text("Name"));

    private static void WideRow(IContainer container, Action<IContainer> compose) => container.Row(row =>
    {
        compose(row.Fixed(500));
        row.Fixed(100).Text("Value");
    });

    private static void Place(string place, IContainer container, Action<ColumnBuilder> compose)
    {
        switch (place)
        {
            case "centre":
                container.AlignCenter().Column(compose);
                break;
            case "right":
                container.AlignRight().Column(compose);
                break;
            case "auto":
                container.Row(row => row.Auto().Column(compose));
                break;
            case "cell":
                container.Table(table =>
                {
                    table.Columns(columns => columns.Flex());
                    table.Cell().AlignMiddle().Column(compose);
                });
                break;
            case "tall":
                container.AlignCenter().MinHeight(18).Column(compose);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(place));
        }
    }

    private static void Block(string block, IContainer container)
    {
        switch (block)
        {
            case "row":
                Row(container);
                break;
            case "row with flex":
                container.Row(row =>
                {
                    row.Fixed(100);
                    row.Flex().Text("Name Value");
                });
                break;
            case "table":
                container.Table(table =>
                {
                    table.Columns(columns =>
                    {
                        columns.Fixed(100);
                        columns.Fixed(60);
                    });
                    table.Cell().Text("Name");
                    table.Cell().Text("Value");
                });
                break;
            case "inline":
                container.Text(text =>
                {
                    text.Inline().Width(100).Text("Name");
                    text.Span(" Value");
                });
                break;
            case "wrap":
                container.Wrap(wrap =>
                {
                    wrap.Item().Width(100).Text("Name");
                    wrap.Item().Width(60).Text("Value");
                });
                break;
            case "row in a cell":
                container.Table(table =>
                {
                    table.Columns(columns => columns.Flex());
                    Row(table.Cell());
                });
                break;
            case "row in columns":
                Row(container.Columns(2, 10));
                break;
            case "row in a line":
                container.Text(text => Row(text.Inline()));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(block));
        }
    }

    private static void Row(IContainer container) => container.Row(row =>
    {
        row.Fixed(100).Text("Name");
        row.Fixed(60).Text("Value");
    });

    private static List<string> Words(string path, int page) =>
        [.. Regex.Split(Poppler.ExtractRawText(path, page), @"\s+").Where(word => word.Length > 0)];

    private static string Save(Action<IContainer> content, Action<PageBuilder>? configure = null, [CallerMemberName] string name = "")
    {
        var path = GeneratedFiles.Save(
            Document.Create(document =>
            {
                document.Settings(settings => settings.Fonts(Fonts).Deterministic());
                document.Page(page =>
                {
                    page.Margin(50);
                    page.DefaultTextStyle(style => style.FontSize(10));
                    configure?.Invoke(page);
                    content(page.Content());
                });
            }).ToBytes(),
            name: name);
        Qpdf.Check(path);
        return path;
    }
}
