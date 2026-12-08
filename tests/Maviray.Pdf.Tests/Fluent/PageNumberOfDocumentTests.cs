using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// PageNumberOf (spec NV-01, TC-02, LK-03): a span that shows the page a section is on, settled over the layout passes,
// read back through poppler. The pages are A4 with 50 pt margins.
public sealed class PageNumberOfDocumentTests
{
    private const double PageHeight = 841.8898;

    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    [Fact]
    public void APageNumberOfShowsASectionsPageForwardAndBack()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().Section("first").Text(text =>
            {
                text.Span("see ");
                text.PageNumberOf("later");
            });
            column.Item().PageBreak();
            column.Item().Height(10);
            column.Item().PageBreak();
            column.Item().Section("later").Text(text =>
            {
                text.Span("back to ");
                text.PageNumberOf("first");
            });
        }));

        Assert.Equal(["see", "3"], Poppler.Words(path, 1).Select(word => word.Text));
        Assert.Equal(["back", "to", "1"], Poppler.Words(path, 3).Select(word => word.Text));
    }

    // Review Focus 4: a section in Roman front matter, from the body, and one in the body, from the front matter.
    [Fact]
    public void APageNumberOfShowsTheSectionsPageInItsFormat()
    {
        var path = GeneratedFiles.Save(Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Deterministic());
            document.Page(page =>
            {
                page.PageNumbers(NumberFormat.LowerRoman);
                page.Content().Column(column =>
                {
                    column.Item().Text(text =>
                    {
                        text.Span("see ");
                        text.PageNumberOf("body");
                    });
                    column.Item().PageBreak();
                    column.Item().Section("preface").Text("Preface");
                });
            });
            document.Page(page =>
            {
                page.PageNumbers(NumberFormat.Decimal);
                page.Content().Column(column =>
                {
                    column.Item().Text(text =>
                    {
                        text.Span("back to ");
                        text.PageNumberOf("preface");
                    });
                    column.Item().PageBreak();
                    column.Item().Section("body").Text("Body");
                });
            });
        }).ToBytes());

        Assert.Equal(["see", "2"], Poppler.Words(path, 1).Select(word => word.Text));
        Assert.Equal(["back", "to", "ii"], Poppler.Words(path, 3).Select(word => word.Text));
    }

    [Fact]
    public void APageNumberOfInAFooterShowsTheSectionsPageOnEveryPage()
    {
        var path = Save(
            content => content.Column(column =>
            {
                column.Item().Height(10);
                column.Item().PageBreak();
                column.Item().Section("terms").Height(10);
                column.Item().PageBreak();
                column.Item().Height(10);
            }),
            page => page.Footer().Text(text => text.PageNumberOf("terms")));

        for (var page = 1; page <= 3; page++)
        {
            Assert.Equal(["2"], Poppler.Words(path, page).Select(word => word.Text));
        }
    }

    [Fact]
    public void ALinkedPageNumberOfIsALink()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().Text(text =>
            {
                text.Span("see page ");
                text.PageNumberOf("terms").Link("terms");
            });
            column.Item().PageBreak();
            column.Item().Section("terms").Height(10);
        }));

        var link = Assert.Single(PdfNavigation.Links(path));
        Assert.Equal(("terms", 1), (link.Dest, link.Page));
        var number = Assert.Single(Poppler.Words(path, 1), word => word.Text == "2");
        Assert.True(link.Covers(number, PageHeight), $"The number at {number.XMin}–{number.XMax} isn't inside {link.Left}–{link.Right}.");
        Assert.DoesNotContain(Poppler.Words(path, 1), word => word.Text == "page" && link.Covers(word, PageHeight));
    }

    [Fact]
    public void APageNumberOfToANameNoSectionHasThrows()
    {
        var error = Assert.Throws<LayoutException>(() => Sample(content => content.Text(text =>
        {
            text.Span("see ");
            text.PageNumberOf("nowhere");
        })).ToBytes());

        Assert.EndsWith("no section named 'nowhere' is drawn in the document.", error.Message, StringComparison.Ordinal);
        Assert.StartsWith("Page 1 > ", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void APageNumberOfNameFollowsTheRule()
    {
        var error = Assert.Throws<ArgumentException>(() => Sample(content => content.Text(text => text.PageNumberOf("a b"))).ToBytes());

        Assert.Equal("name", error.ParamName);
        Assert.StartsWith("'a b' can't name a section: a name is 1 to 127 characters, each an ASCII letter, a digit, '-', '_' or '.'.", error.Message, StringComparison.Ordinal);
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
