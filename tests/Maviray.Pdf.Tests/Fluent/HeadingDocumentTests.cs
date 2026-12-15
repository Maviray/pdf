using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Headings and bookmarks (spec BK-01, BK-02), read back from the file through qpdf. The pages are A4 with 50 pt margins,
// so the content starts 791.8898 pt up.
public sealed class HeadingDocumentTests
{
    private const double PageHeight = 841.8898;

    private const double ContentTop = PageHeight - 50;

    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    [Fact]
    public void AHeadingIsABookmarkAtItsPlace()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().Height(100);
            column.Item().Heading("Payment terms").Height(40);
        }));

        var item = Assert.Single(PdfNavigation.Outline(path));
        Assert.Equal(("Payment terms", 0, 1, null, 0), (item.Title, item.Depth, item.Page, item.Dest, item.Count));
        Assert.Equal(ContentTop - 100, item.Top, 0.001);
        Assert.Equal(1, PdfNavigation.OutlineCount(path));
        Assert.Equal("/UseOutlines", PdfNavigation.Catalog(path).GetProperty("/PageMode").GetString());
        Qpdf.Check(path);
    }

    [Fact]
    public void BookmarksNestByLevel()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().Heading("A", 1).Height(10);
            column.Item().Heading("B", 3).Height(10);
            column.Item().Heading("C", 2).Height(10);
            column.Item().Heading("D", 1).Height(10);
            column.Item().Heading("E", 2).Height(10);
        }));

        var outline = PdfNavigation.Outline(path);
        Assert.Equal(["A", "B", "C", "D", "E"], outline.Select(item => item.Title));
        Assert.Equal([0, 1, 1, 0, 1], outline.Select(item => item.Depth));
        Assert.Equal([2, 0, 0, 1, 0], outline.Select(item => item.Count));
        Assert.Equal(5, PdfNavigation.OutlineCount(path));
    }

    // Spec MN-02: every entry's links and count follow the headings' levels, through a level skipped, a return to the top,
    // and a middle sibling, F, which has both a /Prev and a /Next (P3.17 review, Important 1).
    [Fact]
    public void EveryBookmarkLinksToItsParentSiblingsAndChildren()
    {
        var path = Save(content => content.Column(column =>
        {
            foreach (var (title, level) in new[] { ("A", 1), ("B", 3), ("C", 2), ("D", 1), ("E", 2), ("F", 2), ("G", 3), ("H", 2) })
            {
                column.Item().Heading(title, level).Height(10);
            }
        }));

        Assert.Equal(
            [
                new PdfOutlineLinks("Outlines", null, null, null, "A", "D", 8),
                new PdfOutlineLinks("A", "Outlines", null, "D", "B", "C", 2),
                new PdfOutlineLinks("B", "A", null, "C", null, null, null),
                new PdfOutlineLinks("C", "A", "B", null, null, null, null),
                new PdfOutlineLinks("D", "Outlines", "A", null, "E", "H", 4),
                new PdfOutlineLinks("E", "D", null, "F", null, null, null),
                new PdfOutlineLinks("F", "D", "E", "H", "G", "G", 1),
                new PdfOutlineLinks("G", "F", null, null, null, null, null),
                new PdfOutlineLinks("H", "D", "F", null, null, null, null),
            ],
            PdfNavigation.OutlineLinks(path));
    }

    [Fact]
    public void AFirstHeadingBelowLevelOneIsAtTheTop()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().Heading("Two", 2).Height(10);
            column.Item().Heading("One", 1).Height(10);
        }));

        Assert.Equal([0, 0], PdfNavigation.Outline(path).Select(item => item.Depth));
    }

    [Fact]
    public void AHeadingThatSplitsIsFoundAtItsStart()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().Height(700);
            column.Item().Heading("Long").Column(boxes =>
            {
                for (var i = 0; i < 20; i++)
                {
                    boxes.Item().Width(100).Height(20);
                }
            });
        }));

        var item = Assert.Single(PdfNavigation.Outline(path));
        Assert.Equal(1, item.Page);
        Assert.Equal(ContentTop - 700, item.Top, 0.001);
    }

    [Fact]
    public void AHeadingPointsAtItsContentWhenItAlignsDown()
    {
        var path = Save(content => content.Heading("Low").Height(200).AlignBottom().Text("Low"));

        var item = Assert.Single(PdfNavigation.Outline(path));
        var word = Assert.Single(Poppler.Words(path, 1), word => word.Text == "Low");
        Assert.True(item.Top < ContentTop - 150, $"The bookmark is at {item.Top}, at the slot's top.");
        Assert.True(item.Top > PageHeight - word.YMax, $"The bookmark is at {item.Top}, below the word.");
    }

    [Fact]
    public void ARepeatedHeadingCountsOnce()
    {
        var path = Save(ThreePages, page => page.Header().Heading("Running title").Height(20));

        var item = Assert.Single(PdfNavigation.Outline(path));
        Assert.Equal(("Running title", 1), (item.Title, item.Page));
    }

    [Fact]
    public void AHeadingNeverDrawnHasNoBookmark()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().ShowWhen(_ => false).Heading("a").Height(10);
            column.Item().Heading("b").ShowWhen(_ => false).Height(10);
            column.Item().Height(10);
        }));

        var catalog = PdfNavigation.Catalog(path);
        Assert.False(catalog.TryGetProperty("/Outlines", out _));
        Assert.False(catalog.TryGetProperty("/PageMode", out _));
    }

    [Fact]
    public void ADocumentWithoutHeadingsHasNoOutline()
    {
        var catalog = PdfNavigation.Catalog(Save(content => content.Height(10)));

        Assert.False(catalog.TryGetProperty("/Outlines", out _));
        Assert.False(catalog.TryGetProperty("/PageMode", out _));
    }

    [Fact]
    public void ATitleKeepsItsText()
    {
        var path = Save(content => content.Heading("Счёт № 42 — Ελληνικά").Height(10));

        Assert.Equal("Счёт № 42 — Ελληνικά", Assert.Single(PdfNavigation.Outline(path)).Title);
    }

    [Theory]
    [InlineData("Payment\nterms")]
    [InlineData("Payment\r\nterms")]
    [InlineData("Payment\u2028terms")]
    [InlineData("Payment\rterms")]
    [InlineData("Payment\u0085terms")]
    [InlineData("Payment\u2029terms")]
    public void LineBreaksInATitleAreSpaces(string title)
    {
        var path = Save(content => content.Heading(title).Height(10));

        Assert.Equal("Payment terms", Assert.Single(PdfNavigation.Outline(path)).Title);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    public void ALevelOutsideOneToSixIsRefused(int level)
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => Save(content => content.Heading("x", level)));

        Assert.Equal("level", error.ParamName);
        Assert.StartsWith("A heading's level is 1 to 6.", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ABlankTitleIsRefused(string title)
    {
        var error = Assert.Throws<ArgumentException>(() => Save(content => content.Heading(title)));

        Assert.Equal("title", error.ParamName);
        Assert.StartsWith("A heading's title can't be empty or only white space.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ANullTitleIsRefused()
    {
        Assert.Throws<ArgumentNullException>(() => Save(content => content.Heading(null!)));
    }

    [Fact]
    public void AHeadingChainedWithASectionUsesItsName()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().Section("terms").Heading("Payment terms").Height(10);
            column.Item().Heading("Delivery").Section("delivery").Height(10);
        }));

        Assert.Equal(["terms", "delivery"], PdfNavigation.Outline(path).Select(item => item.Dest));
        Assert.Equal(["delivery", "terms"], PdfNavigation.Destinations(path).Select(destination => destination.Name));
    }

    [Fact]
    public void APageComponentsHeadingCountsOnce()
    {
        var path = Save(ThreePages, page => page.Footer().Component(new FooterHeading("Brand")));

        var item = Assert.Single(PdfNavigation.Outline(path));
        Assert.Equal(("Brand", 1), (item.Title, item.Page));
    }

    [Fact]
    public void ANestedPageComponentsHeadingCountsOnce()
    {
        var path = Save(ThreePages, page => page.Footer().Component(new Nested()));

        var item = Assert.Single(PdfNavigation.Outline(path));
        Assert.Equal(("Brand", 1), (item.Title, item.Page));
    }

    [Fact]
    public void HeadingsAndLinksNest()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().Hyperlink("https://example.com").Heading("Linked").Width(50).Height(10);
            column.Item().Heading("Holder").Hyperlink("https://example.com/2").Width(50).Height(10);
        }));

        Assert.Equal(["Linked", "Holder"], PdfNavigation.Outline(path).Select(item => item.Title));
        Assert.Equal(2, PdfNavigation.Links(path).Count);
    }

    // P3.7 review, Critical 1: a heading around other headings comes before them, and holds them (BK-01).
    [Fact]
    public void AHeadingInsideAnotherFollowsIt()
    {
        var path = Save(content => content.Heading("A").Column(column =>
        {
            column.Item().Height(10);
            column.Item().Heading("B", 2).Height(10);
        }));

        var outline = PdfNavigation.Outline(path);
        Assert.Equal([("A", 0), ("B", 1)], outline.Select(item => (item.Title, item.Depth)));
    }

    [Fact]
    public void AChaptersSubheadingsNestUnderItAcrossPages()
    {
        var path = Save(content => content.Heading("Chapter").Column(column =>
        {
            column.Item().Heading("S1", 2).Height(10);
            column.Item().Height(725);
            column.Item().Heading("S2", 2).Height(10);
        }));

        var outline = PdfNavigation.Outline(path);
        Assert.Equal([("Chapter", 0, 1), ("S1", 1, 1), ("S2", 1, 2)], outline.Select(item => (item.Title, item.Depth, item.Page)));
        Assert.Equal(2, outline[0].Count);
    }

    // P3.7 review, Important 2: chained in either order, a hidden heading and its section have no bookmark (BK-01).
    [Fact]
    public void AHiddenHeadingChainedWithItsSectionHasNoBookmark()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().Heading("T").Section("x").ShowWhen(_ => false).Height(10);
            column.Item().Section("y").Heading("U").ShowWhen(_ => false).Height(10);
            column.Item().Height(10);
        }));

        Assert.False(PdfNavigation.Catalog(path).TryGetProperty("/Outlines", out _));
        Assert.Empty(PdfNavigation.Destinations(path));
    }

    private static void ThreePages(IContainer content) => content.Column(column =>
    {
        column.Item().Height(10);
        column.Item().PageBreak();
        column.Item().Height(10);
        column.Item().PageBreak();
        column.Item().Height(10);
    });

    private static string Save(Action<IContainer> content, Action<PageBuilder>? page = null, [System.Runtime.CompilerServices.CallerMemberName] string name = "") =>
        GeneratedFiles.Save(Sample(content, page).ToBytes(), name: name);

    // A footer that marks a heading on every page it is composed for (spec CO-03).
    private sealed class FooterHeading(string title) : IPageComponent
    {
        public void Compose(IContainer container, PageInfo page) => container.Heading(title).Height(10);
    }

    // A footer component that places another page component, which marks the heading.
    private sealed class Nested : IPageComponent
    {
        public void Compose(IContainer container, PageInfo page) => container.Column(column =>
        {
            column.Item().Height(5);
            column.Item().Component(new FooterHeading("Brand"));
        });
    }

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
