using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Links on spans (spec LK-02): an area on each line the span has text on, checked against the words poppler finds. The
// pages are A4 with 50 pt margins.
public sealed class SpanLinkDocumentTests
{
    private const double PageHeight = 841.8898;

    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    [Fact]
    public void ASpanLinkCoversItsWords()
    {
        var path = Save(content => content.Text(text =>
        {
            text.Span("Read the ");
            text.Span("payment terms").Hyperlink("https://example.com/terms");
            text.Span(" first.");
        }));

        var link = Assert.Single(PdfNavigation.Links(path));
        Assert.Equal("https://example.com/terms", link.Uri);
        var words = Poppler.Words(path, 1);
        Assert.All(words.Where(word => word.Text is "payment" or "terms"), word => AssertCovers(link, word));
        Assert.All(words.Where(word => word.Text is "Read" or "the" or "first."), word => Assert.False(Covers(link, word), word.Text));
    }

    [Fact]
    public void ASpanLinkGetsAnAreaOnEachLine()
    {
        string[] linked = ["payment", "terms", "of", "this", "agreement", "carefully"];
        var path = Save(content => content.Width(150).Text(text =>
        {
            text.Span("Please read the ");
            text.Span(string.Join(' ', linked)).Hyperlink("https://example.com/terms");
            text.Span(" today.");
        }));

        var links = PdfNavigation.Links(path);
        var words = Poppler.Words(path, 1);
        var lines = words.Where(word => linked.Contains(word.Text)).Select(word => Math.Round(word.YMin, 1)).Distinct().Count();
        Assert.True(lines >= 2, $"The linked span is on {lines} line.");
        Assert.Equal(lines, links.Count);
        Assert.All(words.Where(word => linked.Contains(word.Text)), word => Assert.Single(links, link => Covers(link, word)));
        Assert.All(words.Where(word => !linked.Contains(word.Text)), word => Assert.DoesNotContain(links, link => Covers(link, word)));
        var lastOnFirstLine = words.Where(word => Covers(links[0], word)).Max(word => word.XMax);
        Assert.Equal(lastOnFirstLine, links[0].Right, 0.5);
        for (var i = 1; i < links.Count; i++)
        {
            Assert.Equal(links[i - 1].Bottom, links[i].Top, 0.001);
        }
    }

    [Fact]
    public void ASpanLinkRunsOntoTheNextPage()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().Height(720);
            column.Item().Text(text =>
            {
                text.Orphans(1);
                text.Widows(1);
                text.Span(string.Join(' ', Enumerable.Repeat("Zahlungsbedingungen und Lieferbedingungen", 8))).Hyperlink("https://example.com");
            });
        }));

        Assert.Equal([1, 2], PdfNavigation.Links(path).Select(link => link.Page).Distinct());
    }

    [Fact]
    public void PageNumberSpansCanLink()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().Section("terms").Text(text => text.PageNumber().Link("terms"));
        }));

        Assert.Equal("terms", Assert.Single(PdfNavigation.Links(path)).Dest);
    }

    [Fact]
    public void ALaterLinkCallReplacesAnEarlierOne()
    {
        var path = Save(content => content.Section("terms").Text(text => text.Span("x").Hyperlink("https://example.com").Link("terms")));

        var link = Assert.Single(PdfNavigation.Links(path));
        Assert.Equal("terms", link.Dest);
        Assert.False(link.Dictionary.TryGetProperty("/A", out _));
    }

    [Fact]
    public void ASpanLinkToAMissingSectionIsRefused()
    {
        var document = Sample(content => content.Column(column =>
        {
            column.Item().Height(10);
            column.Item().Text(text => text.Span("x").Link("nowhere"));
        }));

        var error = Assert.Throws<LayoutException>(document.ToBytes);
        Assert.Equal("Page 1 > Content > Column > Item 2 > Text: no section named 'nowhere' is drawn in the document.", error.Message);
    }

    [Fact]
    public void SpanLinkArgumentsFollowTheRules()
    {
        var name = Assert.Throws<ArgumentException>(() => Save(content => content.Text(text => text.Span("x").Link("a b"))));
        var url = Assert.Throws<ArgumentException>(() => Save(content => content.Text(text => text.Span("x").Hyperlink("javascript:x"))));

        Assert.StartsWith("'a b' can't name a section", name.Message, StringComparison.Ordinal);
        Assert.Equal("name", name.ParamName);
        Assert.StartsWith("'javascript:x' isn't a web address a link can open", url.Message, StringComparison.Ordinal);
        Assert.Equal("url", url.ParamName);
    }

    // A word is covered when its left and right edges lie inside the area within 0.5 pt, and its middle between the
    // area's top and bottom: poppler's box is the font's, a little taller or shorter than the line.
    private static bool Covers(PdfLinkAnnotation link, PdfWord word)
    {
        var middle = PageHeight - ((word.YMin + word.YMax) / 2);
        return word.XMin >= link.Left - 0.5 && word.XMax <= link.Right + 0.5 && middle > link.Bottom && middle < link.Top;
    }

    private static void AssertCovers(PdfLinkAnnotation link, PdfWord word) =>
        Assert.True(Covers(link, word), $"{word.Text} at {word.XMin}–{word.XMax} isn't inside {link.Left}–{link.Right}.");

    private static string Save(Action<IContainer> content, [System.Runtime.CompilerServices.CallerMemberName] string name = "") =>
        GeneratedFiles.Save(Sample(content).ToBytes(), name: name);

    private static Document Sample(Action<IContainer> content) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Deterministic());
        document.Page(page =>
        {
            page.Size(PageSize.A4);
            page.Margin(50);
            content(page.Content());
        });
    });
}
