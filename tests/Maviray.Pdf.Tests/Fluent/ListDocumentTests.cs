using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Lists in documents (spec LS-01), read back from the files. On A4 with margins of 50 the list is 495.28 wide.
public sealed class ListDocumentTests
{
    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();
    private static readonly string Long = string.Join(' ', Enumerable.Range(1, 400).Select(n => $"word{n}"));

    [Fact]
    public void ItReadsItemByItem()
    {
        var path = Save(content => content.List(list =>
        {
            list.Numbered().Spacing(4);
            list.Item().Text("Open the invoice.");
            list.Item().Column(item =>
            {
                item.Item().Text("Check the address:");
                item.Item().List(inner =>
                {
                    inner.Item().Text("street");
                    inner.Item().Text("town");
                });
            });
        }));

        Assert.Equal(
            ["1.", "Open", "the", "invoice.", "2.", "Check", "the", "address:", "\u2022", "street", "\u2022", "town"],
            Words(path));
    }

    [Fact]
    public void AMarkerSharesItsItemsFirstBaseline()
    {
        var path = Save(content => content.List(list => list.Numbered().Item().Text(Long)));

        var words = Poppler.Words(path, 1);
        var marker = words.First(word => word.Text == "1.");
        var lines = words.Where(word => word.Text.StartsWith("word", StringComparison.Ordinal)).ToList();
        Assert.Equal(lines[0].YMin, marker.YMin, 0.01);
        Assert.Equal(marker.XMax + 5, lines[0].XMin, 0.05);
        Assert.All(lines.GroupBy(word => word.YMin), line => Assert.Equal(lines[0].XMin, line.Min(word => word.XMin), 0.05));
    }

    // A list in a header, in a document with a page count, is laid out in several passes and drawn on every page.
    [Fact]
    public void ItCountsFromItsStartOnEveryPageAndPass()
    {
        var path = Save(
            content => content.Column(column =>
            {
                column.Item().List(list =>
                {
                    list.Numbered(start: 3);
                    list.Item().Text("first");
                    list.Item().PageBreak();
                    list.Item().Text("second");
                });
            }),
            page =>
            {
                page.Header().List(list =>
                {
                    list.Numbered(NumberFormat.UpperLetters);
                    list.Item().ShowWhen(info => info.IsFirst).Text("once");
                    list.Item().Text(text => text.PageCount());
                });
            });

        Assert.Equal(["A.", "once", "B.", "2", "3.", "first"], Words(path, 1));
        Assert.Equal(["A.", "2", "4.", "second"], Words(path, 2));
    }

    [Fact]
    public void ItFlowsThroughColumns()
    {
        var path = Save(content => content.Columns(2, 20).List(list =>
        {
            list.Numbered();
            for (var n = 1; n <= 100; n++)
            {
                list.Item().Text($"item{n}");
            }
        }));

        var words = Words(path);
        Assert.Equal(Enumerable.Range(1, 100).SelectMany(n => new[] { $"{n}.", $"item{n}" }), words);
        var places = Poppler.Words(path, 1).ToDictionary(word => word.Text);
        Assert.Equal(places["item1"].XMin + 257.64, places["item100"].XMin, 0.05);
    }

    [Fact]
    public void AnAutoItemIsAsWideAsItsList()
    {
        var path = Save(content => content.Row(row =>
        {
            row.Spacing(10);
            row.Auto().List(list => list.Item().Text("auto"));
            row.Auto().List(list => list.Item().ShowWhen(_ => false).Text("hidden"));
            row.Flex().Text("after");
        }));

        var words = Poppler.Words(path, 1).ToDictionary(word => word.Text);
        Assert.Equal(3, words.Count);
        Assert.Equal(words["auto"].XMax + 20, words["after"].XMin, 0.05);
    }

    // Eight points are left at the foot of page 1, so only the first item, which takes no height, is done there. The list
    // is as wide as that item, and the second has no room for its indent.
    [Theory]
    [InlineData("centre", false)]
    [InlineData("right", false)]
    [InlineData("auto", false)]
    [InlineData("nested", false)]
    [InlineData("centre", true)]
    [InlineData("auto", true)]
    public void ItMovesOnWhereOnlyAnEmptyItemFits(string place, bool hidden)
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().Height(733.89).Text("top");
            Place(place, column.Item(), list =>
            {
                list.Numbered();
                var first = list.Item();
                if (hidden)
                {
                    first.ShowWhen(_ => false).Text("hidden");
                }

                list.Item().Text("second");
            });
        }));

        Assert.Equal(["top"], Words(path, 1));
        Assert.Equal(place == "nested" ? ["\u2022", "1.", "second"] : ["1.", "second"], Words(path, 2));
    }

    // Columns refuse an infinite width.
    [Fact]
    public void ItMovesOnWithColumnsInIt()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().Height(733.89).Text("top");
            column.Item().AlignCenter().List(list =>
            {
                _ = list.Item();
                list.Item().Columns(2, 10).Text("second");
            });
        }));

        Assert.Equal(["top"], Words(path, 1));
        Assert.Equal(["\u2022", "second"], Words(path, 2));
    }

    // The first item's row is 100 wide and shows nothing, and the second item is narrower.
    [Theory]
    [InlineData("centre")]
    [InlineData("auto")]
    [InlineData("cell")]
    public void ItIsAsWideAsAnItemThatShowsNothing(string place)
    {
        var path = Save(content => Place(place, content, list =>
        {
            list.Item().Row(row =>
            {
                row.Fixed(100).Text("");
                row.Flex().Text("");
            });
            list.Item().Text("short");
        }));

        Assert.Equal(["\u2022", "short"], Words(path));
    }

    // A header's error has a text of its own, and the sizes in it tell what is wrong.
    [Fact]
    public void AHeadersListNarrowerThanItsIndentSaysWhatItNeeds()
    {
        var error = Assert.Throws<LayoutException>(() => Save(
            content => content.Text("text"),
            page => page.Header().List(list => list.Indent(500).Item().Text("text"))));

        Assert.StartsWith("Page 1 > Header > List > Item 1: the header must fit in full", error.Message, StringComparison.Ordinal);
        Assert.Contains("The space is 495.28 \u00D7 741.89 pt, and it needs 500 \u00D7 13.62 pt.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AMarkersFontThatIsNotRegisteredIsNamedByItsPath()
    {
        var error = Assert.Throws<LayoutException>(() => Save(content => content.List(list =>
        {
            list.MarkerStyle(style => style.FontFamily("Nowhere"));
            list.Item().Text("text");
        })));

        Assert.StartsWith("Page 1 > Content > List > Item 1 > Marker > Text: ", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AMarkerItsFontLacksIsReported()
    {
        var diagnostics = new List<Diagnostic>();
        _ = Save(
            content => content.List(list =>
            {
                list.Bullet("\u4E00");
                list.Item().Text("one");
                list.Item().Text("two");
            }),
            handler: diagnostics.Add);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticKind.MissingGlyph, diagnostic.Kind);
        Assert.Equal("Page 1 > Content > List > Item 1 > Marker > Text", diagnostic.ElementPath);
    }

    private static void Place(string place, IContainer container, Action<ListBuilder> compose)
    {
        switch (place)
        {
            case "centre":
                container.AlignCenter().List(compose);
                break;
            case "right":
                container.AlignRight().List(compose);
                break;
            case "auto":
                container.Row(row => row.Auto().List(compose));
                break;
            case "nested":
                container.AlignCenter().List(outer => outer.Item().List(compose));
                break;
            case "cell":
                container.Table(table =>
                {
                    table.Columns(columns => columns.Flex());
                    table.Cell().AlignMiddle().List(compose);
                });
                break;
        }
    }

    private static List<string> Words(string path, int page = 1) =>
        [.. Regex.Split(Poppler.ExtractRawText(path, page), @"\s+").Where(word => word.Length > 0)];

    private static string Save(
        Action<IContainer> content,
        Action<PageBuilder>? configure = null,
        Action<Diagnostic>? handler = null,
        [CallerMemberName] string name = "")
    {
        var path = GeneratedFiles.Save(
            Document.Create(document =>
            {
                document.Settings(settings =>
                {
                    settings.Fonts(Fonts).Deterministic();
                    if (handler is not null)
                    {
                        settings.OnDiagnostic(handler);
                    }
                });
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
