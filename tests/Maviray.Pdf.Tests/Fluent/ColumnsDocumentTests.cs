using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Columns in documents (spec FL-01, NA-01), read back from the files. On A4 with margins of 50, Columns(2, 12) gives
// two columns 241.6378 wide, from x 50 and 303.6378, 741.8898 high; items of 20 go 37 to a column.
public sealed class ColumnsDocumentTests
{
    private const string NeedsABoundedWidth = "columns need a bounded width, which a Row's Auto item, an element in a line of text and an item of a wrap don't give.";

    // Paragraphs of 40 words that fill 50 pages of two columns, found while building (P3.21 plan, ruling 13).
    private const int FiftyPagesOfParagraphs = 580;

    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    [Fact]
    public void TermsInTwoColumnsCopyOutInOrder()
    {
        var words = Enumerable.Range(1, 1500).Select(i => $"Wort{i}").ToList();

        var path = Save(content => content.Columns(2, 12).Text(string.Join(" ", words)));

        var pages = Poppler.MediaBoxes(path).Count;
        Assert.True(pages > 1, $"The words took {pages} page.");
        Assert.Equal(words, Matches(RawText(path, pages), @"Wort\d+"));
        for (var page = 1; page <= pages; page++)
        {
            Assert.All(Poppler.Words(path, page), word => Assert.True(
                (word.XMin >= 49.5 && word.XMax <= 292.1378) || (word.XMin >= 303.1378 && word.XMax <= 545.7756),
                $"{word.Text} on page {page} runs from {word.XMin} to {word.XMax}."));
        }
    }

    // The tenth item is in the first column, the fiftieth and sixtieth in the second, all on page 1: each is recorded
    // once, where it is drawn, though page 2's items run into its second column, so its measure draws page 1's columns
    // again.
    [Fact]
    public void SectionsHeadingsAndLinksInColumnsAreRecordedOnce()
    {
        var path = Save(content => content.Columns(2, 12).Column(column =>
        {
            for (var n = 1; n <= 120; n++)
            {
                var item = n switch
                {
                    10 => column.Item().Link("zweiter-teil"),
                    50 => column.Item().Section("zweiter-teil"),
                    60 => column.Item().Heading("Zweiter Teil"),
                    _ => column.Item(),
                };
                item.Height(20).Text($"Posten {n}");
            }
        }));

        var destination = Assert.Single(PdfNavigation.Destinations(path), destination => destination.Name == "zweiter-teil");
        var heading = Assert.Single(PdfNavigation.Outline(path));
        var link = Assert.Single(PdfNavigation.Links(path));

        Assert.Equal(2, Poppler.MediaBoxes(path).Count);
        Assert.Equal(1, destination.Page);
        Assert.Equal(551.8898, destination.Top, 0.5);
        Assert.Equal(("Zweiter Teil", 1), (heading.Title, heading.Page));
        Assert.Equal(351.8898, heading.Top, 0.5);
        Assert.Equal(1, link.Page);
        Assert.Equal(611.8898, link.Top, 0.5);
        Assert.Equal(50, link.Left, 0.5);
    }

    // A footer of 20 leaves 721.8898, so 36 items to a column and 72 to a page; page 2's 58 run into its second
    // column, so its measure draws page 1's columns again.
    [Fact]
    public void ATallyInColumnsIsCountedOnce()
    {
        var path = Save(
            page => page.Footer().Height(20).Component(new Printed("Posten")),
            content => content.Columns(2, 12).Column(column =>
            {
                for (var n = 1; n <= 130; n++)
                {
                    column.Item().Tally("Posten", 1).Height(20).Text($"Posten {n}");
                }
            }));

        var pages = Poppler.ExtractText(path).Split('\f');

        Assert.Equal(2, Poppler.MediaBoxes(path).Count);
        Assert.Contains("Posten=72", pages[0], StringComparison.Ordinal);
        Assert.Contains("Posten=58", pages[1], StringComparison.Ordinal);
    }

    // The KeepTogether doesn't fit the rest of the first column, and the empty second one can't hold it either, so it
    // splits there, as at the top of a page (#179's review). The items after it run into the second columns of pages 2
    // and 3, so their measures draw page 1's columns again; only the real draw reports it.
    [Fact]
    public void AKeepTogetherTallerThanAColumnIsReportedOnce()
    {
        var seen = new List<Diagnostic>();

        _ = Save(
            _ => { },
            content => content.Columns(2, 12).Column(column =>
            {
                column.Item().Height(100).Text("Vorne");
                column.Item().KeepTogether().Column(group =>
                {
                    for (var n = 1; n <= 50; n++)
                    {
                        group.Item().Height(20).Text($"Posten {n}");
                    }
                });
                for (var n = 51; n <= 150; n++)
                {
                    column.Item().Height(20).Text($"Posten {n}");
                }
            }),
            settings => settings.OnDiagnostic(seen.Add));

        var diagnostic = Assert.Single(seen);
        Assert.Equal(
            (DiagnosticKind.KeepTogetherBroken, 1, "Page 1 > Content > Columns > Column > Item 2 > KeepTogether"),
            (diagnostic.Kind, diagnostic.PageNumber, diagnostic.ElementPath));
    }

    // The fifth item lands on page 1, where it is hidden. Page 2's items run into its second column, so its measure
    // replays page 1's columns, on page 1, where the item stays hidden, and the items after it keep their places.
    [Fact]
    public void AShowWhenInColumnsIsDecidedOnThePageItIsDrawnOn()
    {
        var path = Save(content => content.Columns(2, 12).Column(column =>
        {
            for (var n = 1; n <= 120; n++)
            {
                var item = n == 5 ? column.Item().ShowWhen(info => info.Number == 2) : column.Item();
                item.Height(20).Text($"Posten {n}");
            }
        }));

        var pages = Poppler.MediaBoxes(path).Count;

        Assert.Equal(2, pages);
        Assert.Equal(Enumerable.Range(1, 120).Where(n => n != 5).Select(n => $"Posten {n}"), Matches(RawText(path, pages), @"Posten \d+"));
    }

    [Fact]
    public void APageCountInColumnsCountsThePages()
    {
        var path = Save(content => content.Columns(2, 12).Column(column =>
        {
            column.Item().Text(text =>
            {
                text.Span("Seite ");
                text.PageNumber();
                text.Span(" von ");
                text.PageCount();
            });
            for (var n = 1; n <= 100; n++)
            {
                column.Item().Height(20).Text($"Posten {n}");
            }
        }));

        Assert.Equal(2, Poppler.MediaBoxes(path).Count);
        Assert.Contains("Seite 1 von 2", Poppler.ExtractText(path).Split('\f')[0], StringComparison.Ordinal);
    }

    // Columns(2, 12) of Columns(2, 6) give four columns 117.8189 wide. A footer of 20 leaves 36 items to each, so page 1
    // holds 144, with the fifth hidden there, and page 2's 85 run into its outer second column, so its measure replays
    // page 1's outer columns, each of which replays its inner ones on page 1.
    [Fact]
    public void InNestedColumnsShowWhenAndTalliesAreDecidedOnThePageTheyAreDrawnOn()
    {
        var path = Save(
            page => page.Footer().Height(20).Component(new Printed("Posten")),
            content => content.Columns(2, 12).Columns(2, 6).Column(column =>
            {
                for (var n = 1; n <= 230; n++)
                {
                    var item = n == 5 ? column.Item().ShowWhen(info => info.Number == 2) : column.Item();
                    item.Tally("Posten", 1).Height(20).Text($"Posten {n}");
                }
            }));

        var pages = Poppler.ExtractText(path).Split('\f');

        Assert.Equal(2, Poppler.MediaBoxes(path).Count);
        Assert.Contains("Posten=144", pages[0], StringComparison.Ordinal);
        Assert.Contains("Posten=85", pages[1], StringComparison.Ordinal);
        Assert.Equal(Enumerable.Range(1, 230).Where(n => n != 5).Select(n => $"Posten {n}"), Matches(RawText(path, 2), @"Posten \d+"));
    }

    // The header of 20 leaves 36 rows of 20 to a column. Page 2's rows run into its second column, so its measure replays
    // page 1's columns. The header heads each column, at its top.
    [Fact]
    public void ATableInColumnsRepeatsItsHeaderAtTheTopOfEachColumn()
    {
        var path = Save(content => content.Columns(2, 12).Table(table =>
        {
            table.Columns(columns => columns.Flex());
            table.Header(header => header.Cell().Height(20).Text("Kopf"));
            for (var n = 1; n <= 120; n++)
            {
                table.Cell().Height(20).Text($"Zeile {n}");
            }
        }));

        Assert.Equal(2, Poppler.MediaBoxes(path).Count);
        Assert.Equal(Enumerable.Range(1, 120).Select(n => $"Zeile {n}"), Matches(RawText(path, 2), @"Zeile \d+"));
        for (var page = 1; page <= 2; page++)
        {
            var heads = Poppler.Words(path, page).Where(word => word.Text == "Kopf").OrderBy(word => word.XMin).ToList();
            Assert.Equal([50, 303.6], heads.Select(word => Math.Round(word.XMin, 1)));
            Assert.Equal(heads[0].YMin, heads[1].YMin, 0.01);
            Assert.True(heads[0].YMax < 70, $"The header on page {page} ends at {heads[0].YMax}.");
        }
    }

    // The flex item is 380.2756 wide, from x 165, so its columns are 185.1378 wide, from x 165 and 360.1378. The row
    // splits, and its columns go on on page 2.
    [Fact]
    public void ColumnsInARowsFlexItemShareItsWidth()
    {
        var path = Save(content => content.Row(row =>
        {
            row.Spacing(15);
            row.Fixed(100).Text("Rand");
            row.Flex().Columns(2, 10).Column(column =>
            {
                for (var n = 1; n <= 100; n++)
                {
                    column.Item().Height(20).Text($"Posten {n}");
                }
            });
        }));

        Assert.Equal(2, Poppler.MediaBoxes(path).Count);
        Assert.Equal(Lefts(1, 37, 165).Concat(Lefts(38, 74, 360.1)), Lefts(path, 1));
        Assert.Equal(Lefts(75, 100, 165), Lefts(path, 2));
    }

    // The flex cell is 395.2756 wide, from x 150, so its columns are 192.6378 wide, from x 150 and 352.6378.
    [Fact]
    public void ColumnsInATableCellShareItsWidth()
    {
        var path = Save(content => content.Table(table =>
        {
            table.Columns(columns => columns.Fixed(100).Flex());
            table.Cell().Text("Rand");
            table.Cell().Columns(2, 10).Column(column =>
            {
                for (var n = 1; n <= 50; n++)
                {
                    column.Item().Height(20).Text($"Posten {n}");
                }
            });
        }));

        Assert.Single(Poppler.MediaBoxes(path));
        Assert.Equal(Lefts(1, 37, 150).Concat(Lefts(38, 50, 352.6)), Lefts(path, 1));
    }

    // The header's columns hold the page number in the first and the page count in the second, on every page.
    [Fact]
    public void ColumnsInAHeaderShowEachPagesNumber()
    {
        var path = Save(
            page => page.Header().Columns(2, 12).Column(column =>
            {
                column.Item().Text(text =>
                {
                    text.Span("Seite ");
                    text.PageNumber();
                });
                column.Item().PageBreak();
                column.Item().Text(text =>
                {
                    text.Span("von ");
                    text.PageCount();
                });
            }),
            content => content.Column(column =>
            {
                column.Item().Text("Eins");
                column.Item().PageBreak();
                column.Item().Text("Zwei");
                column.Item().PageBreak();
                column.Item().Text("Drei");
            }));

        var pages = Poppler.ExtractText(path).Split('\f');

        Assert.Equal(3, Poppler.MediaBoxes(path).Count);
        for (var page = 1; page <= 3; page++)
        {
            var words = Poppler.Words(path, page);
            Assert.Equal(50, Assert.Single(words, word => word.Text == "Seite").XMin, 0.05);
            Assert.Equal(303.6378, Assert.Single(words, word => word.Text == "von").XMin, 0.05);
            Assert.Contains($"Seite {page}", pages[page - 1], StringComparison.Ordinal);
            Assert.Contains("von 3", pages[page - 1], StringComparison.Ordinal);
        }
    }

    // The contents lists 70 headings, one to a page from page 2. It fills its first column and goes on in the second, at
    // the same top, and each entry ends with its heading's page.
    [Fact]
    public void AContentsInColumnsFillsThemInTurn()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().Columns(2, 12).TableOfContents();
            for (var k = 1; k <= 70; k++)
            {
                column.Item().PageBreak();
                column.Item().Heading($"Kapitel {k}").Text($"Kapitel {k}");
            }
        }));

        var words = Poppler.Words(path, 1);
        var titles = words.Where(word => word.Text == "Kapitel").OrderBy(word => word.XMin > 300).ThenBy(word => word.YMin).ToList();
        var entries = titles.Select(title =>
        {
            var line = words.Where(word => Math.Abs(word.YMin - title.YMin) < 1 && word.XMin > title.XMin && word.XMin < title.XMin + 241.6378).ToList();
            var numbers = line.Where(word => word.Text.All(char.IsAsciiDigit)).OrderBy(word => word.XMin).ToList();
            return (Title: int.Parse(numbers[0].Text, CultureInfo.InvariantCulture), Page: int.Parse(numbers[^1].Text, CultureInfo.InvariantCulture));
        });
        var second = titles.Where(title => title.XMin > 300).ToList();

        Assert.Equal(71, Poppler.MediaBoxes(path).Count);
        Assert.Equal(Enumerable.Range(1, 70).Select(k => (k, k + 1)), entries);
        Assert.NotEmpty(second);
        Assert.Equal(titles[0].YMin, second[0].YMin, 0.01);
        Assert.All(titles, title => Assert.Equal(title.XMin > 300 ? 303.6378 : 50, title.XMin, 0.05));
    }

    // The note names the page of a section after the columns; the stamp, the last item, is drawn on page 2, in its second
    // column, and composed for that page. Page 2's items run into its second column, so its measure replays page 1's.
    [Fact]
    public void APageNumberOfAndAPageComponentInColumnsShowTheirPages()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().Columns(2, 12).Column(flow =>
            {
                flow.Item().Text(text =>
                {
                    text.Span("Ziel auf Seite ");
                    text.PageNumberOf("ziel");
                });
                for (var n = 1; n <= 130; n++)
                {
                    flow.Item().Height(20).Text($"Posten {n}");
                }

                flow.Item().Component(new Stamp());
            });
            column.Item().PageBreak();
            column.Item().Section("ziel").Text("Ziel");
        }));

        var pages = Poppler.ExtractText(path).Split('\f');

        Assert.Equal(3, Poppler.MediaBoxes(path).Count);
        Assert.Contains("Ziel auf Seite 3", pages[0], StringComparison.Ordinal);
        Assert.Contains("Gedruckt auf Seite 2 von 3", pages[1], StringComparison.Ordinal);
        Assert.Equal(303.6378, Assert.Single(Poppler.Words(path, 2), word => word.Text == "Gedruckt").XMin, 0.05);
        Assert.Equal(Enumerable.Range(1, 130).Select(n => $"Posten {n}"), Matches(RawText(path, 3), @"Posten \d+"));
    }

    [Fact]
    public void ColumnsInARowsAutoItemThrow()
    {
        var error = Assert.Throws<LayoutException>(() => Save(content => content.Row(row => row.Auto().Columns(2).Text("x"))));

        Assert.Equal("Page 1 > Content > Row > Auto 1 > Columns: " + NeedsABoundedWidth, error.Message);
    }

    [Fact]
    public void ColumnsInALineOfTextThrow()
    {
        var error = Assert.Throws<LayoutException>(() => Save(content => content.Text(text =>
        {
            text.Span("a ");
            text.Inline().Columns(2).Text("x");
        })));

        Assert.EndsWith(": " + NeedsABoundedWidth, error.Message, StringComparison.Ordinal);
    }

    // The receipt's content has at most 560, and its five items take 100 of the first column, 124 wide from x 20, so
    // the page is 140 (P3.21 plan, ruling 9).
    [Fact]
    public void UnderAutoHeightAShortFlowStaysInTheFirstColumn()
    {
        var path = Save(
            page =>
            {
                page.Size(300, 600);
                page.Margin(20);
                page.AutoHeight();
            },
            content => content.Columns(2, 12).Column(column =>
            {
                for (var n = 1; n <= 5; n++)
                {
                    column.Item().Height(20).Text($"Posten {n}");
                }
            }));

        var box = Assert.Single(Poppler.MediaBoxes(path));

        Assert.Equal((300, 140), (Math.Round(box.Width, 2), Math.Round(box.Height, 2)));
        Assert.All(Poppler.Words(path, 1), word => Assert.True(word.XMax < 144.5, $"{word.Text} ends at {word.XMax}."));
    }

    [Fact]
    public void AFiftyPageFlowKeepsEveryWordInOrder()
    {
        var path = Save(content => FiftyPages(content.Columns(2, 12)));

        var pages = Poppler.MediaBoxes(path).Count;

        Assert.Equal(50, pages);
        Assert.Equal(Enumerable.Range(1, 40 * FiftyPagesOfParagraphs).Select(i => $"Wort{i}"), Matches(RawText(path, pages), @"Wort\d+"));
    }

    // The paragraphs of the fifty-page flow, numbered through.
    internal static void FiftyPages(IContainer container, int paragraphs = FiftyPagesOfParagraphs) => container.Column(column =>
    {
        for (var p = 0; p < paragraphs; p++)
        {
            column.Item().Text(string.Join(" ", Enumerable.Range((40 * p) + 1, 40).Select(i => $"Wort{i}")));
        }
    });

    private static string RawText(string path, int pages) =>
        string.Join("\n", Enumerable.Range(1, pages).Select(page => Poppler.ExtractRawText(path, page)));

    private static List<string> Matches(string text, string pattern) => [.. Regex.Matches(text, pattern).Select(match => match.Value)];

    // Each item's number and where its "Posten" starts, rounded to a tenth, by number.
    private static List<(int Item, double Left)> Lefts(string path, int page)
    {
        var words = Poppler.Words(path, page);
        return [.. words
            .Select((word, i) => (Word: word, Next: i + 1 < words.Count ? words[i + 1].Text : ""))
            .Where(pair => pair.Word.Text == "Posten" && pair.Next.All(char.IsAsciiDigit) && pair.Next.Length > 0)
            .Select(pair => (Item: int.Parse(pair.Next, CultureInfo.InvariantCulture), Left: Math.Round(pair.Word.XMin, 1)))
            .OrderBy(item => item.Item)];
    }

    private static IEnumerable<(int Item, double Left)> Lefts(int first, int last, double left) =>
        Enumerable.Range(first, last - first + 1).Select(n => (n, left));

    private static string Save(Action<IContainer> content, [System.Runtime.CompilerServices.CallerMemberName] string name = "") =>
        Save(_ => { }, content, null, name);

    private static string Save(Action<PageBuilder> page, Action<IContainer> content, Action<SettingsBuilder>? settings = null, [System.Runtime.CompilerServices.CallerMemberName] string name = "") =>
        GeneratedFiles.Save(
            Document.Create(document =>
            {
                document.Settings(builder =>
                {
                    builder.Fonts(Fonts).Deterministic().Compression(CompressionLevel.NoCompression);
                    settings?.Invoke(builder);
                });
                document.Page(builder =>
                {
                    builder.Margin(50);
                    page(builder);
                    builder.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10));
                    content(builder.Content());
                });
            }).ToBytes(),
            name: name);

    // Prints the page it is drawn on and the page count.
    private sealed class Stamp : IPageComponent
    {
        public void Compose(IContainer container, PageInfo page) =>
            container.Text(string.Create(CultureInfo.InvariantCulture, $"Gedruckt auf Seite {page.Number} von {page.Count}"));
    }

    // Prints the page's tally of a key, as Posten=72 (spec CO-06).
    private sealed class Printed(string key) : IPageComponent
    {
        public void Compose(IContainer container, PageInfo page) =>
            container.Text(string.Create(CultureInfo.InvariantCulture, $"{key}={page.Tally(key)}"));
    }
}
