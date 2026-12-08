using System.Security.Cryptography;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// The contents page (spec TC-01, TC-02): an entry for each heading down to its depth, with a dot leader and the page
// number flush right, read back through poppler. The pages are A4 with 50 pt margins, so the content runs from 50 to
// 545.2756 pt across.
public sealed class TableOfContentsDocumentTests
{
    private const double Left = 50;

    private const double Right = 545.2756;

    private const double PageHeight = 841.8898;

    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    [Fact]
    public void AContentsListsTheHeadingsToLevelThree()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().TableOfContents();
            column.Item().PageBreak();
            column.Item().Heading("Alpha", 1).Text("Alpha");
            column.Item().PageBreak();
            column.Item().Heading("Beta", 2).Text("Beta");
            column.Item().PageBreak();
            column.Item().Heading("Gamma", 3).Text("Gamma");
            column.Item().PageBreak();
            column.Item().Heading("Delta", 4).Text("Delta");
        }));

        Assert.Equal(["Alpha", "2", "Beta", "3", "Gamma", "4"], Listed(path, 1));
        Assert.Contains(PdfNavigation.Outline(path), item => item.Title == "Delta");
    }

    // Review Focus 4: each number is its heading's page's label, in front matter and in the body.
    [Fact]
    public void ContentsNumbersAreTheirPagesLabels()
    {
        var path = GeneratedFiles.Save(Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Deterministic());
            document.Page(page =>
            {
                page.Size(PageSize.A4).Margin(50).PageNumbers(NumberFormat.LowerRoman);
                page.Content().Column(column =>
                {
                    column.Item().TableOfContents();
                    column.Item().PageBreak();
                    column.Item().Heading("Preface").Text("Preface");
                });
            });
            document.Page(page =>
            {
                page.Size(PageSize.A4).Margin(50).PageNumbers(NumberFormat.Decimal);
                page.Content().Column(column =>
                {
                    column.Item().Heading("Body").Text("Body");
                    column.Item().PageBreak();
                    column.Item().Heading("More").Text("More");
                });
            });
        }).ToBytes());

        Assert.Equal(["Preface", "ii", "Body", "1", "More", "2"], Listed(path, 1));
    }

    [Fact]
    public void AContentsListsHeadingsBeforeIt()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().Heading("Intro").Text("Opening");
            column.Item().TableOfContents();
            column.Item().PageBreak();
            column.Item().Heading("Body").Text("Main");
        }));

        Assert.Equal(["Opening", "Intro", "1", "Body", "2"], Listed(path, 1));
    }

    [Fact]
    public void EntriesIndentByLevel()
    {
        var byDefault = Poppler.Words(ThreeLevels(_ => { }, "EntriesIndentByLevelDefault"), 1);
        var wider = Poppler.Words(ThreeLevels(toc => toc.Indent(20), "EntriesIndentByLevelWider"), 1);

        string[] titles = ["Alpha", "Beta", "Gamma"];
        for (var level = 1; level <= 3; level++)
        {
            var title = titles[level - 1];
            Assert.Equal(Left + (12 * (level - 1)), Assert.Single(byDefault, word => word.Text == title).XMin, 0.5);
            Assert.Equal(Left + (20 * (level - 1)), Assert.Single(wider, word => word.Text == title).XMin, 0.5);
        }
    }

    [Fact]
    public void APageNumberIsFlushRight()
    {
        var words = Poppler.Words(ThreeLevels(_ => { }), 1);

        var numbers = words.Where(word => word.Text.All(char.IsAsciiDigit)).ToList();
        Assert.Equal(3, numbers.Count);
        Assert.All(numbers, number => Assert.Equal(Right, number.XMax, 0.5));
    }

    [Fact]
    public void SpacingGoesBetweenEntries()
    {
        static double Gap(string path)
        {
            var words = Poppler.Words(path, 1);
            return words.Single(word => word.Text == "Beta").YMin - words.Single(word => word.Text == "Alpha").YMin;
        }

        var close = Gap(ThreeLevels(_ => { }, "SpacingGoesBetweenEntriesClose"));
        var spaced = Gap(ThreeLevels(toc => toc.Spacing(10), "SpacingGoesBetweenEntriesSpaced"));

        Assert.Equal(close + 10, spaced, 0.5);
    }

    [Fact]
    public void ALevelsStyleApplies()
    {
        var words = Poppler.Words(ThreeLevels(toc => toc.Level(1, style => style.FontSize(20))), 1);

        static double Height(PdfWord word) => word.YMax - word.YMin;
        var alpha = Height(words.Single(word => word.Text == "Alpha"));
        var beta = Height(words.Single(word => word.Text == "Beta"));
        Assert.True(alpha > 1.5 * beta, $"Alpha is {alpha} pt tall and Beta {beta} pt.");
    }

    [Fact]
    public void TwoContentsListTheSameHeadingsToTheirOwnDepths()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().TableOfContents(toc => toc.Levels(1));
            column.Item().PageBreak();
            column.Item().TableOfContents();
            column.Item().PageBreak();
            column.Item().Heading("One", 1).Text("First");
            column.Item().Heading("Two", 2).Text("Second");
            column.Item().Heading("Three", 3).Text("Third");
        }));

        Assert.Equal(["One", "3"], Listed(path, 1));
        Assert.Equal(["One", "3", "Two", "3", "Three", "3"], Listed(path, 2));
    }

    [Fact]
    public void AContentsWithoutHeadingsTakesNoSpace()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().TableOfContents();
            column.Item().Section("after").Height(10);
        }));

        var destination = Assert.Single(PdfNavigation.Destinations(path));
        Assert.Equal(841.8898 - 50, destination.Top, 0.001);
    }

    // Title 45 wraps to two lines. 44 one-line entries leave room for its first line on page 1, but not for both, so it
    // starts page 2 whole.
    [Fact]
    public void ALongContentsRunsOntoTheNextPageBetweenEntries()
    {
        static string Tag(int i) => $"Item{i:D2}x";
        static string Title(int i) => i == 45 ? Tag(i) + " " + string.Join(' ', Enumerable.Repeat("lorem ipsum dolor", 8)) : Tag(i);
        var path = Save(content => content.Column(column =>
        {
            column.Item().TableOfContents();
            column.Item().PageBreak();
            for (var i = 1; i <= 80; i++)
            {
                column.Item().Heading(Title(i)).Text(Tag(i));
            }
        }));

        var pages = PdfNavigation.Outline(path).ToDictionary(item => item.Title.Split(' ')[0], item => item.Page);
        var first = Listed(path, 1);
        var second = Listed(path, 2);
        Assert.NotEmpty(first);
        Assert.Equal(Tag(45), second[0]);
        Assert.Equal(24, second.Count(word => word is "lorem" or "ipsum" or "dolor"));
        Assert.DoesNotContain(first, word => word is "lorem" or "ipsum" or "dolor");
        var entries = Entries(Poppler.Words(path, 1)).Concat(Entries(Poppler.Words(path, 2))).ToList();
        Assert.Equal(Enumerable.Range(1, 80).Select(i => (Tag(i), pages[Tag(i)].ToString(System.Globalization.CultureInfo.InvariantCulture))), entries);
    }

    // The entry pushes the 741 pt blocks on by a page, the content being 741.89 pt tall, so the heading moves from page 9
    // to 10, and the third pass lists it there (Review Focus 4).
    [Fact]
    public void ContentsThatPushTheBodyOnSettleWithTheNewNumbers()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().TableOfContents();
            for (var i = 0; i < 8; i++)
            {
                column.Item().Height(741);
            }

            column.Item().Height(720);
            column.Item().Heading("Late").Height(10);
        }));

        Assert.Equal(["Late", "10"], Listed(path, 1));
        Assert.Equal(10, Assert.Single(PdfNavigation.Outline(path)).Page);
    }

    [Fact]
    public void AContentsTitleRaisesDiagnosticsAsText()
    {
        var seen = new List<Diagnostic>();
        var document = Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Deterministic().OnDiagnostic(seen.Add));
            document.Page(page => page.Content().Column(column =>
            {
                column.Item().TableOfContents();
                column.Item().Heading("中").Text("Han");
            }));
        });

        Assert.NotEmpty(document.ToBytes());
        var missing = Assert.Single(seen, diagnostic => diagnostic.Kind == DiagnosticKind.MissingGlyph);
        Assert.EndsWith("TableOfContents > Entry 1 > Title > Text", missing.ElementPath, StringComparison.Ordinal);
    }

    // Each part of an entry has its own path, so under PDF/A a font without a full stop is reported in the leader, and
    // one without the page's digit in the number, not in the title (L-05).
    [Theory]
    [InlineData('1', "Leader")]
    [InlineData('.', "Number")]
    public void AnEntrysPartsHaveTheirOwnPaths(char mapped, string part)
    {
        // A space, A, B and either the digit 1 or the full stop.
        var fonts = new FontRegistry().RegisterNotoSans().Register("Test Font", new TestFontBuilder().Map(mapped, 2).Build());
        var document = Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(fonts).Deterministic().Conformance(PdfConformance.PdfA2b));
            document.Page(page => page.Content().Column(column =>
            {
                column.Item().TableOfContents(toc => toc.Level(1, style => style.FontFamily("Test Font")));
                column.Item().Heading("AB").Text("Body");
            }));
        });

        var error = Assert.Throws<LayoutException>(document.ToBytes);

        Assert.EndsWith($"TableOfContents > Entry 1 > {part} > Text", error.ElementPath, StringComparison.Ordinal);
    }

    // A 30 pt item leaves the title no width once the number and the leader's least length are taken (Review Focus 2).
    [Fact]
    public void AContentsTooNarrowForItsTitlesThrows()
    {
        var error = Assert.Throws<LayoutException>(() => Sample(content => content.Column(column =>
        {
            column.Item().Row(row => row.Fixed(30).TableOfContents());
            column.Item().Heading("Wide").Text("Wide");
        })).ToBytes());

        Assert.Matches(@"TableOfContents > Entry 1 > Title > Text: a character is [\d.]+ pt wide and the space is", error.Message);
    }

    [Fact]
    public void AnEntryIsALinkToItsHeading()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().TableOfContents();
            column.Item().PageBreak();
            column.Item().Height(10);
            column.Item().PageBreak();
            column.Item().Height(100);
            column.Item().Heading("Plain").Text("Plain");
        }));

        var link = Assert.Single(PdfNavigation.Links(path));
        Assert.Equal((1, null, 3), (link.Page, link.Dest, link.DestPage));
        Assert.Equal(Left, link.Left, 0.001);
        Assert.Equal(Right, link.Right, 0.001);
        Assert.Equal(PageHeight - 150, link.DestTop!.Value, 0.001);
        Assert.Equal(Assert.Single(PdfNavigation.Outline(path)).Top, link.DestTop!.Value, 0.001);
        Assert.All(Poppler.Words(path, 1), word => Assert.True(link.Covers(word, PageHeight), $"{word.Text} isn't inside the link."));
    }

    [Fact]
    public void AnEntryOfAChainedHeadingLinksToItsSection()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().TableOfContents();
            column.Item().PageBreak();
            column.Item().Section("terms").Heading("Payment terms").Text("Terms");
        }));

        var link = Assert.Single(PdfNavigation.Links(path));
        Assert.Equal(("terms", 1, (int?)null), (link.Dest, link.Page, link.DestPage));
    }

    [Fact]
    public void AnEntryLinksBackToAnEarlierPage()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().Heading("Before").Text("Before");
            column.Item().PageBreak();
            column.Item().TableOfContents();
        }));

        var link = Assert.Single(PdfNavigation.Links(path));
        Assert.Equal((2, 1), (link.Page, link.DestPage));
        Assert.Equal(PageHeight - 50, link.DestTop!.Value, 0.001);
    }

    // RG-01: P3.7's HeadingsAndLinksNest document, which has links and headings but no contents, keeps the bytes 97106b9
    // wrote, so its object numbers don't move for the reserved pages. The hash is a development build's (issue #147).
    [Fact]
    public void ADocumentWithoutContentsKeepsItsObjectNumbers()
    {
        var bytes = Sample(content => content.Column(column =>
        {
            column.Item().Hyperlink("https://example.com").Heading("Linked").Width(50).Height(10);
            column.Item().Heading("Holder").Hyperlink("https://example.com/2").Width(50).Height(10);
        })).ToBytes();

        DevelopmentBuild.SkipUnless();
        Assert.Equal("3ea18ee1a5ee8d63d51650e09d496776eea43454008892c09215e4532d00356a", Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    [Fact]
    public void ContentsArgumentsFollowTheRules()
    {
        void Throws<T>(Action<TableOfContentsBuilder> configure, string paramName, string? message)
            where T : ArgumentException
        {
            var error = Assert.Throws<T>(() => Sample(content => content.TableOfContents(configure)).ToBytes());
            Assert.Equal(paramName, error.ParamName);
            if (message is not null)
            {
                Assert.StartsWith(message, error.Message, StringComparison.Ordinal);
            }
        }

        Throws<ArgumentOutOfRangeException>(toc => toc.Levels(0), "count", "A contents lists 1 to 6 levels.");
        Throws<ArgumentOutOfRangeException>(toc => toc.Levels(7), "count", "A contents lists 1 to 6 levels.");
        Throws<ArgumentOutOfRangeException>(toc => toc.Level(0, style => style), "level", "A heading's level is 1 to 6.");
        Throws<ArgumentOutOfRangeException>(toc => toc.Level(7, style => style), "level", "A heading's level is 1 to 6.");
        Throws<ArgumentOutOfRangeException>(toc => toc.Indent(-1), "indent", "A length must be zero or more, and finite.");
        Throws<ArgumentOutOfRangeException>(toc => toc.Spacing(double.NaN), "spacing", "A length must be zero or more, and finite.");
        Throws<ArgumentNullException>(toc => toc.Level(1, null!), "style", null);
        Throws<ArgumentException>(toc => toc.Level(1, _ => null!), "style", "The style function returned null.");
        var none = Assert.Throws<ArgumentNullException>(() => Sample(content => content.TableOfContents(null!)).ToBytes());
        Assert.Equal("configure", none.ParamName);
    }

    // A contents element over headings at levels 1, 2 and 3 on page 2.
    private static string ThreeLevels(Action<TableOfContentsBuilder> configure, [System.Runtime.CompilerServices.CallerMemberName] string name = "") =>
        Save(
            content => content.Column(column =>
            {
                column.Item().TableOfContents(configure);
                column.Item().PageBreak();
                column.Item().Heading("Alpha", 1).Text("First");
                column.Item().Heading("Beta", 2).Text("Second");
                column.Item().Heading("Gamma", 3).Text("Third");
            }),
            name: name);

    // The words of a page, without the leaders' full stops.
    private static List<string> Listed(string path, int page) =>
        [.. Poppler.Words(path, page).Where(word => !word.Text.All(c => c == '.')).Select(word => word.Text)];

    // Each entry's tag, top to bottom, with the number that ends it: the first number on the tag's line or below. Poppler
    // lists a page's words block by block, so the order of the words doesn't pair them.
    private static IEnumerable<(string Tag, string Number)> Entries(IReadOnlyList<PdfWord> words)
    {
        var numbers = new Queue<PdfWord>(words.Where(word => word.Text.All(char.IsAsciiDigit)).OrderBy(word => word.YMin));
        foreach (var tag in words.Where(word => word.Text.StartsWith("Item", StringComparison.Ordinal)).OrderBy(word => word.YMin))
        {
            while (numbers.Peek().YMax < tag.YMin)
            {
                _ = numbers.Dequeue();
            }

            yield return (tag.Text, numbers.Dequeue().Text);
        }
    }

    private static string Save(Action<IContainer> content, Action<PageBuilder>? page = null, [System.Runtime.CompilerServices.CallerMemberName] string name = "") =>
        GeneratedFiles.Save(Sample(content, page).ToBytes(), name: name);

    private static Document Sample(Action<IContainer> content, Action<PageBuilder>? page = null) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Deterministic());
        document.Page(builder =>
        {
            builder.Size(PageSize.A4);
            builder.Margin(50);
            page?.Invoke(builder);
            content(builder.Content());
        });
    });
}
