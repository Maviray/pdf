using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// A row's Auto item that goes on over a page keeps all its content (#280). The page is A4 with margins of 50, so 741.89
// high inside, and a line of the text is 13.62 high: 54 lines.
public sealed class AutoItemDocumentTests
{
    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    [Fact]
    public void ALongTextBesideAFinishedItemGoesOn()
    {
        var path = Save(content => content.Row(row => row.Auto().Row(inner =>
        {
            inner.Flex().Text(string.Join('\n', Enumerable.Range(1, 57)));
            inner.Flex().Height(100).Text("side");
        })));

        Assert.Equal([.. Enumerable.Range(1, 54).Select(line => $"{line}"), "side"], Words(path, 1));
        Assert.Equal(["55", "56", "57", "next"], Words(path, 2));
    }

    // On page 2 the table is wider than on page 1, because the item below it is.
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void WhatFollowsATableThatGoesOnIsThere(bool inAnotherAutoItem, bool isARow)
    {
        var path = Save(content => content.Row(row => (inAnotherAutoItem ? Auto(row.Auto()) : row.Auto()).Column(inner =>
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
            if (isARow)
            {
                inner.Item().Row(last =>
                {
                    last.Fixed(100).Text("a text that");
                    last.Fixed(80).Text("stands below");
                });
            }
            else
            {
                inner.Item().Text("a text that stands below");
            }
        })));

        Assert.Equal(["short", "text"], Words(path, 1));
        Assert.Equal(["after", "the", "break", "a", "text", "that", "stands", "below", "next"], Words(path, 2));
    }

    // The search for the scale measures the row at many sizes before it is drawn.
    [Theory]
    [InlineData(30)]
    [InlineData(40)]
    [InlineData(50)]
    public void WhatFollowsATableInAShrinkToFitIsThere(double height)
    {
        var path = Save(content => content.Height(height).ShrinkToFit().Row(row => row.Auto().Column(inner =>
        {
            SpanningTable(inner.Item());
            inner.Item().Text("a text that stands below");
        })));

        Assert.Equal(["aa", "bb", "one", "two", "three", "four", "five", "a", "text", "that", "stands", "below", "next"], Words(path, 1));
    }

    // Unshrunk, the row is wider than the page. At the scale that is chosen, the width measured at a smaller one is too wide.
    [Theory]
    [InlineData(36, 100)]
    [InlineData(38, 120)]
    public void AWideRowInAShrinkToFitIsSaved(double height, int letters)
    {
        var path = Save(content => content.Height(height).ShrinkToFit().Row(row => row.Auto().Column(inner =>
        {
            SpanningTable(inner.Item());
            inner.Item().Text(new string('n', letters));
        })));

        Assert.Equal(["aa", "bb", "one", "two", "three", "four", "five", new string('n', letters), "next"], Words(path, 1));
    }

    // Columns draws in the height of its tallest column, after it measured and reset the row.
    [Fact]
    public void WhatFollowsATableInColumnsIsThere()
    {
        var path = Save(content => content.Columns(2, 20).Row(row => row.Auto().Column(inner =>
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
            inner.Item().Text("a text that stands below");
        })));

        Assert.Equal(["short", "text", "after", "the", "break", "a", "text", "that", "stands", "below", "next"], Words(path, 1));
    }

    // Its second row spans both columns, which counts for neither width, so at an infinite width its text is narrow.
    private static void SpanningTable(IContainer container) => container.Table(table =>
    {
        table.Columns(columns =>
        {
            columns.Flex();
            columns.Flex();
        });
        table.Cell().Text("aa");
        table.Cell().Text("bb");
        table.Cell(columnSpan: 2).Text("one two three four five");
    });

    private static IContainer Auto(IContainer container)
    {
        IContainer? item = null;
        container.Row(row => item = row.Auto());
        return item!;
    }

    private static List<string> Words(string path, int page) =>
        [.. Regex.Split(Poppler.ExtractRawText(path, page), @"\s+").Where(word => word.Length > 0)];

    private static string Save(Action<IContainer> compose, [CallerMemberName] string name = "")
    {
        var path = GeneratedFiles.Save(
            Document.Create(document =>
            {
                document.Settings(settings => settings.Fonts(Fonts).Deterministic());
                document.Page(page =>
                {
                    page.Margin(50);
                    page.DefaultTextStyle(style => style.FontSize(10));
                    page.Content().Column(column =>
                    {
                        compose(column.Item());
                        column.Item().Text("next");
                    });
                });
            }).ToBytes(),
            name: name);
        Qpdf.Check(path);
        return path;
    }
}
