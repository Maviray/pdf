using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Columns in documents (spec FL-01, NA-01), read back from the files. On A4 with margins of 50, Columns(2, 12) gives
// two columns 241.6378 wide, from x 50 and 303.6378, 741.8898 high; items of 20 go 37 to a column.
public sealed class ColumnsDocumentTests
{
    private const string NeedsABoundedWidth = "columns need a bounded width, which a Row's Auto item and an element in a line of text don't give.";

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

    // Prints the page's tally of a key, as Posten=72 (spec CO-06).
    private sealed class Printed(string key) : IPageComponent
    {
        public void Compose(IContainer container, PageInfo page) =>
            container.Text(string.Create(CultureInfo.InvariantCulture, $"{key}={page.Tally(key)}"));
    }
}
