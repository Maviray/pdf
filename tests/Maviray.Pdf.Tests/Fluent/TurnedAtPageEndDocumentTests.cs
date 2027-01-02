using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// A turned element's content has the height that is left on the page as its width (TR-03). Content that needs more width
// than it has threw there, though the next page has the room (#288). The page is 200 x 200 with margins of 10.
public sealed class TurnedAtPageEndDocumentTests
{
    private const double INNER_HEIGHT = 180;

    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    // The widths are 24.9 for the text, and 60 for the others. A character of the text is 5.56 wide. A wrap and columns
    // fill the whole width, so "next" goes on page 3 there.
    [Theory]
    [InlineData("text", 0)]
    [InlineData("text", 4)]
    [InlineData("downward text", 4)]
    [InlineData("indented text", 4)]
    [InlineData("inline", 50)]
    [InlineData("row", 0)]
    [InlineData("row", 50)]
    [InlineData("table", 50)]
    [InlineData("wrap", 50)]
    [InlineData("column", 50)]
    [InlineData("columns", 4)]
    [InlineData("list", 50)]
    [InlineData("turned twice more", 4)]
    public void ContentWithoutTheWidthItNeedsGoesToTheNextPage(string content, double left)
    {
        var pages = Pages(Save(left, item => Turn(item, content)));

        Assert.Equal(["top"], pages[0]);
        Assert.Equal("Total", pages[1][0]);
        Assert.Equal(["top", "Total", "next"], pages.SelectMany(words => words));
    }

    [Theory]
    [InlineData("row")]
    [InlineData("auto")]
    [InlineData("cell")]
    [InlineData("table header")]
    [InlineData("table footer")]
    [InlineData("row span")]
    [InlineData("padding")]
    [InlineData("centred")]
    [InlineData("layers")]
    [InlineData("kept")]
    [InlineData("required")]
    [InlineData("list")]
    public void WhatItStandsInGoesWithIt(string place)
    {
        var path = Save(4, item => Put(item, place, inner => inner.TurnLeft().Text("Total")));

        Assert.Equal([["top"], ["Total", "next"]], Pages(path));
    }

    // The first column has 22 left below "head", and the second has 62. So nothing needs to be shrunk.
    [Fact]
    public void InColumnsThatShrinkToFitItGoesToTheNextColumn()
    {
        var shrunk = Save(62, item => HeadAndLabel(item.ShrinkToFit()));
        var plain = Save(62, HeadAndLabel, name: nameof(InColumnsThatShrinkToFitItGoesToTheNextColumn) + "-Plain");

        Assert.Equal([["top", "head", "Total"], ["next"]], Pages(shrunk));
        Assert.Equal(Poppler.Words(plain, 1), Poppler.Words(shrunk, 1));

        static void HeadAndLabel(IContainer container) => container.Columns(2).Column(column =>
        {
            column.Item().Height(40).Text("head");
            Turn(column.Item(), "row");
        });
    }

    // An Auto item asks its column again, as wide as what it shows. There the box is small enough to fit, and the label isn't.
    // The block hasn't begun in the whole space, so it doesn't begin there either (#278).
    [Theory]
    [InlineData("table")]
    [InlineData("column")]
    public void BelowABoxInAnAutoItemTheWholeBlockGoesToTheNextPage(string block)
    {
        var path = Save(INNER_HEIGHT, item => item.Row(row => row.Auto().Column(column =>
        {
            column.Item().Height(120).Width(40).Text("top");
            BoxLabelAndRow(column.Item(), block);
        })));

        Assert.Equal([["top"], ["box", "Total", "Name", "Value", "next"]], Pages(path));
    }

    // In the whole space the table begins, and only its label moves on. So it does in the column's own width.
    [Theory]
    [InlineData("centred")]
    [InlineData("auto")]
    public void ATableThatHasBegunStays(string place)
    {
        var path = Save(80, item => Put(item, place, inner => inner.Column(column =>
        {
            column.Item().Text("head");
            column.Item().Table(table =>
            {
                table.Columns(columns => columns.Fixed(60));
                table.Cell().Height(30).Text("first");
                Turn(table.Cell(), "row");
            });
        })));

        Assert.Equal([["top", "head", "first"], ["Total", "next"]], Pages(path));
    }

    [Theory]
    [InlineData("text", 30)]
    [InlineData("row", 62)]
    [InlineData("table", 62)]
    [InlineData("wrap", 62)]
    public void WithTheWidthItNeedsItStays(string content, double left)
    {
        var path = Save(left, item => Turn(item, content));

        Assert.Equal([["top", "Total"], ["next"]], Pages(path));
    }

    // No page has the room, so the error says what the content needs, and where it is.
    [Theory]
    [InlineData("text", 4, "Text: a character is 5.56 pt wide and the space is 4 pt.")]
    [InlineData("row", 50, "Row: its fixed and auto items and spacing need 60 pt, and the space is 50 pt.")]
    [InlineData("table", 50, "Table: its fixed columns need 60 pt, and the space is 50 pt.")]
    [InlineData(
        "wrap",
        50,
        "Wrap > Item 1 > Width: an item of a wrap must fit in full, because it is set in a line whole. The space is 50 \u00D7 \u221E pt.")]
    public void InABoxThatIsTooLowTheErrorSaysWhatItNeeds(string content, double height, string reason)
    {
        var first = Assert.Throws<LayoutException>(() => Create(INNER_HEIGHT, item => Turn(item.Height(height), content)));
        var inWrap = Assert.Throws<LayoutException>(
            () => Create(INNER_HEIGHT, item => item.Wrap(wrap => Turn(wrap.Item().Height(height), content))));
        var inText = Assert.Throws<LayoutException>(
            () => Create(INNER_HEIGHT, item => item.Text(text => Turn(text.Inline().Height(height), content))));
        var inHeader = Assert.Throws<LayoutException>(() => Create(INNER_HEIGHT, _ => { }, header => Turn(header.Height(height), content)));

        Assert.Equal($"Page 1 > Content > Column > Item 1 > Height > TurnLeft > {reason}", first.Message);
        Assert.Equal($"Page 1 > Content > Column > Item 1 > Wrap > Item 1 > Height > TurnLeft > {reason}", inWrap.Message);
        Assert.Equal($"Page 1 > Content > Column > Item 1 > Text > Inline 1 > Height > TurnLeft > {reason}", inText.Message);
        Assert.Equal($"Page 1 > Header > Height > TurnLeft > {reason}", inHeader.Message);
    }

    // The element that can't place it may have an error of its own, as it has for content that isn't turned.
    [Fact]
    public void AnElementAroundItCanHaveAnErrorOfItsOwn()
    {
        var shrunk = Assert.Throws<LayoutException>(() => Create(INNER_HEIGHT, item => Turn(item.ShrinkToFit().Height(50), "row")));
        var inHeader = Assert.Throws<LayoutException>(() => Create(INNER_HEIGHT, _ => { }, header => header.Height(50).Column(column =>
        {
            column.Item().Text("Title");
            Turn(column.Item(), "row");
        })));

        Assert.StartsWith("Page 1 > Content > Column > Item 1 > ShrinkToFit: it doesn't fit in full ", shrunk.Message, StringComparison.Ordinal);
        Assert.StartsWith("Page 1 > Header > Height > Column: the header must fit in full, ", inHeader.Message, StringComparison.Ordinal);
    }

    // The path names the row, so the width and the height are the row's too, not its layer's.
    [Fact]
    public void InALayerTheErrorHasTheSpaceThatTheContentHad()
    {
        var error = Assert.Throws<LayoutException>(() => Create(INNER_HEIGHT, item => item.Layers(layers =>
        {
            layers.Main().Height(50);
            Turn(layers.Layer(), "row");
        })));

        Assert.Equal(
            "Page 1 > Content > Column > Item 1 > Layers > Layer 2 > TurnLeft > Row: its fixed and auto items and spacing need 60 pt, and the space is 50 pt.",
            error.Message);
        Assert.Equal((50, 180), (error.AvailableWidth, error.AvailableHeight));
    }

    // A font that isn't there isn't on the next page either.
    [Fact]
    public void AnErrorThatHasNothingToDoWithTheSpaceIsThrownWhereItIs()
    {
        var error = Assert.Throws<LayoutException>(
            () => Create(4, item => item.TurnLeft().Text(text => text.Span("Total").FontFamily("Nowhere"))));

        Assert.StartsWith(
            "Page 1 > Content > Column > Item 2 > TurnLeft > Text: the font family 'Nowhere' isn't registered.",
            error.Message,
            StringComparison.Ordinal);
    }

    // The error for content that is too narrow names an element, and through it the whole document. A program that collects
    // its errors must not keep every document that failed.
    [Fact]
    public void AnErrorThatIsKeptDoesntKeepTheDocument()
    {
        var (error, held) = Fail();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.Equal("Page 1 > Content > Column > Item 1 > ShowWhen > Width > Row", error.ElementPath);
        Assert.False(held.IsAlive);
        GC.KeepAlive(error);
    }

    // With room for a character and not for the word, the word is cut, as in any narrow box. A MinHeight moves it on.
    [Fact]
    public void AMinHeightKeepsAWordWhole()
    {
        var cut = Save(20, item => item.TurnLeft().Text("Total"));
        var whole = Save(20, item => item.MinHeight(30).TurnLeft().Text("Total"), name: nameof(AMinHeightKeepsAWordWhole) + "-Whole");

        Assert.Equal([["top", "Tot", "al"], ["next"]], Pages(cut));
        Assert.Equal([["top"], ["Total", "next"]], Pages(whole));
    }

    /// <summary>The error of a document that is too narrow, and something that only the document holds.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (LayoutException Error, WeakReference Held) Fail()
    {
        var held = new StrongBox<bool>(true);
        var error = Assert.Throws<LayoutException>(
            () => Create(INNER_HEIGHT, item => item.ShowWhen(_ => held.Value).Width(50).Row(row => row.Fixed(60))));
        return (error, new(held));
    }

    private static void Turn(IContainer container, string content)
    {
        var turned = content == "downward text" ? container.TurnRight() : container.TurnLeft();
        switch (content)
        {
            case "text":
            case "downward text":
                turned.Text("Total");
                break;
            case "indented text":
                turned.Text(text =>
                {
                    text.FirstLineIndent(2);
                    text.Span("Total");
                });
                break;
            case "inline":
                turned.Text(text => text.Inline().Width(60).Text("Total"));
                break;
            case "row":
                turned.Row(row =>
                {
                    row.Fixed(40).Text("Total");
                    row.Fixed(20);
                });
                break;
            case "table":
                turned.Table(table =>
                {
                    table.Columns(columns =>
                    {
                        columns.Fixed(40);
                        columns.Fixed(20);
                    });
                    table.Cell().Text("Total");
                });
                break;
            case "wrap":
                turned.Wrap(wrap => wrap.Item().Width(60).Text("Total"));
                break;
            case "column":
                turned.Column(column =>
                {
                    column.Item().Height(5);
                    Turn(column.Item().TurnRight(), "row");
                });
                break;
            case "columns":
                turned.Columns(2).Text("Total");
                break;
            case "list":
                turned.List(list => list.Item().Width(60).Text("Total"));
                break;
            default:
                turned.TurnLeft().TurnLeft().Text("Total");
                break;
        }
    }

    private static void BoxLabelAndRow(IContainer container, string block)
    {
        if (block == "column")
        {
            container.Column(column => Add(column.Item));
        }
        else
        {
            container.Table(table =>
            {
                table.Columns(columns => columns.Flex());
                Add(() => table.Cell());
            });
        }

        static void Add(Func<IContainer> next)
        {
            next().MaxWidth(150).AspectRatio(2).Text("box");
            Turn(next(), "row");
            next().Row(row =>
            {
                row.Fixed(50).Text("Name");
                row.Fixed(50).Text("Value");
            });
        }
    }

    private static void Put(IContainer container, string place, Action<IContainer> compose)
    {
        switch (place)
        {
            case "row":
                container.Row(row =>
                {
                    compose(row.Flex());
                    row.Flex();
                });
                break;
            case "auto":
                container.Row(row =>
                {
                    compose(row.Auto());
                    row.Flex();
                });
                break;
            case "cell":
                container.Table(table =>
                {
                    table.Columns(columns => columns.Flex());
                    compose(table.Cell());
                });
                break;
            case "table header":
                container.Table(table =>
                {
                    table.Columns(columns => columns.Flex());
                    table.Header(header => compose(header.Cell()));
                    table.Cell().Height(2);
                });
                break;
            case "table footer":
                container.Table(table =>
                {
                    table.Columns(columns => columns.Flex());
                    table.Cell().Height(2);
                    table.Footer(footer => compose(footer.Cell()));
                });
                break;
            case "row span":
                container.Table(table =>
                {
                    table.Columns(columns =>
                    {
                        columns.Flex();
                        columns.Flex();
                    });
                    compose(table.Cell(rowSpan: 2));
                    table.Cell().Height(2);
                    table.Cell().Height(2);
                });
                break;
            case "padding":
                compose(container.Border(1, Color.FromHex("#000000")).PaddingHorizontal(7));
                break;
            case "centred":
                compose(container.AlignCenter());
                break;
            case "layers":
                container.Layers(layers => compose(layers.Main()));
                break;
            case "kept":
                compose(container.KeepTogether());
                break;
            case "required":
                compose(container.RequireSpace(3));
                break;
            default:
                container.List(list => compose(list.Item()));
                break;
        }
    }

    private static List<List<string>> Pages(string path) =>
        [.. Enumerable.Range(1, Poppler.MediaBoxes(path).Count).Select(page => Words(Poppler.ExtractRawText(path, page)))];

    private static List<string> Words(string text) => [.. Regex.Split(text, @"\s+").Where(word => word.Any(char.IsLetter))];

    private static string Save(double left, Action<IContainer> compose, [CallerMemberName] string name = "")
    {
        var path = GeneratedFiles.Save(Create(left, compose), name: name);
        Qpdf.Check(path);
        return path;
    }

    /// <summary>A document whose item has <paramref name="left"/> points left of its page's height.</summary>
    private static byte[] Create(double left, Action<IContainer> compose, Action<IContainer>? header = null) =>
        Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Deterministic());
            document.Page(page =>
            {
                page.Size(200, 200);
                page.Margin(10);
                page.DefaultTextStyle(style => style.FontSize(10));
                header?.Invoke(page.Header());
                page.Content().Column(column =>
                {
                    if (left < INNER_HEIGHT)
                    {
                        column.Item().Height(INNER_HEIGHT - left).Text("top");
                    }

                    compose(column.Item());
                    column.Item().Text("next");
                });
            });
        }).ToBytes();
}
