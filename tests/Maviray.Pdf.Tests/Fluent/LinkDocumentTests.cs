using System.Text;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Links on containers (spec LK-02 to LK-04), read back from the file through qpdf. The pages are A4 with 50 pt margins,
// so the content starts 791.8898 pt up and 50 pt in.
public sealed class LinkDocumentTests
{
    private const double PageHeight = 841.8898;

    private const double ContentTop = PageHeight - 50;

    private const double ContentRight = 595.2756 - 50;

    private const string AddressRule = "isn't a web address a link can open: it must be absolute, with the scheme http, https, mailto or tel.";

    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    [Fact]
    public void AContainerLinkCoversItsChild()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().Height(100);
            column.Item().Hyperlink("https://example.com").Width(200).Height(30);
        }));

        var link = Assert.Single(PdfNavigation.Links(path));
        AssertArea(link, 1, 50, ContentTop - 130, 250, ContentTop - 100);
        Assert.Equal("https://example.com/", link.Uri);
        Assert.Null(link.Dest);
        Assert.Equal([0, 0, 0], link.Dictionary.GetProperty("/Border").EnumerateArray().Select(value => value.GetInt32()));
        Assert.Equal(4, link.Dictionary.GetProperty("/F").GetInt32());
        Qpdf.Check(path);
    }

    [Fact]
    public void ALinkToASectionUsesItsName()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().Link("terms").Width(100).Height(20);
            column.Item().Section("terms").Height(10);
        }));

        var link = Assert.Single(PdfNavigation.Links(path));
        Assert.Equal("terms", link.Dest);
        Assert.False(link.Dictionary.TryGetProperty("/A", out _));
    }

    [Fact]
    public void ALinkThatSplitsGetsAnAreaOnEachPage()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().Section("terms").Height(700);
            column.Item().Link("terms").Column(boxes =>
            {
                for (var i = 0; i < 20; i++)
                {
                    boxes.Item().Width(100).Height(20);
                }
            });
        }));

        var links = PdfNavigation.Links(path);
        Assert.Equal(2, links.Count);
        AssertArea(links[0], 1, 50, ContentTop - 740, 150, ContentTop - 700);
        AssertArea(links[1], 2, 50, ContentTop - 360, 150, ContentTop);
    }

    [Fact]
    public void ALinkInAFooterIsOnEveryPage()
    {
        var path = Save(ThreePages, page => page.Footer().Hyperlink("https://example.com/footer").Width(100).Height(10));

        Assert.Equal([1, 2, 3], PdfNavigation.Links(path).Select(link => link.Page));
    }

    [Fact]
    public void AnEmptyLinkAreaIsntWritten()
    {
        var bytes = Sample(content => content.Hyperlink("https://example.com")).ToBytes();
        var path = GeneratedFiles.Save(bytes);

        Assert.Empty(PdfNavigation.Links(path));
        Assert.DoesNotContain("/Annots", Encoding.Latin1.GetString(bytes), StringComparison.Ordinal);
    }

    [Fact]
    public void NestedLinksAreBothWritten()
    {
        var path = Save(content => content.Hyperlink("https://a.example").Padding(10).Hyperlink("https://b.example").Width(50).Height(20));

        Assert.Equal(["https://a.example/", "https://b.example/"], PdfNavigation.Links(path).Select(link => link.Uri));
    }

    // The area is what the child draws (LK-02; P3.6 review, Critical 1), wherever its container places it in its slot.
    [Fact]
    public void ALinkCoversCentredContent()
    {
        var path = Save(content => content.Hyperlink("https://example.com").AlignCenter().Text("Centred"));

        AssertCoversOnly(path, ["Centred"]);
    }

    [Fact]
    public void ALinkCoversCentredText()
    {
        var path = Save(content => content.Hyperlink("https://example.com").Text(text =>
        {
            text.AlignCenter();
            text.Span("Centred text");
        }));

        AssertCoversOnly(path, ["Centred", "text"]);
    }

    [Fact]
    public void ALinkCoversRightAlignedTextInATableCell()
    {
        var path = Save(content => content.Table(table =>
        {
            table.Columns(columns =>
            {
                columns.Flex();
                columns.Fixed(150);
            });
            table.Cell().Text("Amount");
            table.Cell().Hyperlink("https://example.com").AlignRight().Text("EUR 12.00");
        }));

        AssertCoversOnly(path, ["EUR", "12.00"]);
    }

    [Fact]
    public void ALinkCoversAMiddleAlignedChild()
    {
        var path = Save(content => content.Hyperlink("https://example.com").Height(100).AlignMiddle().Text("Middle"));

        AssertCoversOnly(path, ["Middle"]);
    }

    [Fact]
    public void ALinkCoversItsBackground()
    {
        var path = Save(content => content.Hyperlink("https://example.com").Background(Color.FromRgb(200, 220, 255)).Padding(10).Text("Button"));

        var link = AssertCoversOnly(path, ["Button"]);
        Assert.Equal(50, link.Left, 0.001);
        Assert.Equal(ContentRight, link.Right, 0.001);
    }

    [Fact]
    public void ALinkCoversJustifiedLines()
    {
        var path = Save(content => content.Hyperlink("https://example.com").Text(text =>
        {
            text.Justify();
            text.Span(string.Join(' ', Enumerable.Repeat("Zahlungsbedingungen und Lieferbedingungen", 6)));
        }));

        var link = Assert.Single(PdfNavigation.Links(path));
        Assert.Equal(50, link.Left, 0.01);
        Assert.Equal(ContentRight, link.Right, 0.01);
    }

    [Theory]
    [InlineData("https://bücher.example/straße?q=ä#frag", "https://xn--bcher-kva.example/stra%C3%9Fe?q=%C3%A4#frag")]
    [InlineData("mailto:jürgen@bücher.example", "mailto:j%C3%BCrgen@xn--bcher-kva.example")]
    [InlineData("tel:+49 30 1234", "tel:+49%2030%201234")]
    [InlineData("HTTPS://Example.COM:8443/A%20b", "https://example.com:8443/A%20b")]
    [InlineData("https://example.com", "https://example.com/")]
    [InlineData("http://[::1]:8080/x", "http://[::1]:8080/x")]
    public void WebAddressesAreWrittenInAscii(string given, string written)
    {
        var path = Save(content => content.Hyperlink(given).Width(10).Height(10));

        Assert.Equal(written, Assert.Single(PdfNavigation.Links(path)).Uri);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///c:/x.pdf")]
    [InlineData("ftp://example.com/x")]
    [InlineData("example.com")]
    [InlineData("")]
    public void OtherAddressesAreRefused(string url)
    {
        var error = Assert.Throws<ArgumentException>(() => Save(content => content.Hyperlink(url)));

        Assert.StartsWith($"'{url}' {AddressRule}", error.Message, StringComparison.Ordinal);
        Assert.Equal("url", error.ParamName);
    }

    [Fact]
    public void ANullAddressIsRefused()
    {
        Assert.Throws<ArgumentNullException>(() => Save(content => content.Hyperlink(null!)));
    }

    [Fact]
    public void LinkNamesFollowTheSectionRules()
    {
        var error = Assert.Throws<ArgumentException>(() => Save(content => content.Link("a b")));

        Assert.StartsWith("'a b' can't name a section", error.Message, StringComparison.Ordinal);
        Assert.Equal("name", error.ParamName);
    }

    [Fact]
    public void ALinkToAMissingSectionIsRefused()
    {
        var document = Sample(content => content.Column(column =>
        {
            column.Item().Height(10);
            column.Item().Link("nowhere").Width(10).Height(10);
        }));

        var error = Assert.Throws<LayoutException>(document.ToBytes);
        Assert.Equal("Page 1 > Content > Column > Item 2 > Link: no section named 'nowhere' is drawn in the document.", error.Message);
        var folder = Directory.CreateTempSubdirectory("maviray-links-");
        try
        {
            Assert.Throws<LayoutException>(() => document.Save(Path.Combine(folder.FullName, "missing.pdf")));
            Assert.Empty(folder.GetFiles());
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void ALinkToAMissingSectionIsRefusedBeforeAnythingIsWritten()
    {
        var document = Sample(
            content => content.Column(column =>
            {
                column.Item().Height(10);
                column.Item().Link("nowhere").Width(10).Height(10);
            }),
            page => page.Footer().Text(text => text.PageCount()));

        using var stream = new MemoryStream();
        var error = Assert.Throws<LayoutException>(() => document.Save(stream));
        Assert.Equal("Page 1 > Content > Column > Item 2 > Link: no section named 'nowhere' is drawn in the document.", error.Message);
        Assert.Equal(0, stream.Length);
    }

    [Fact]
    public void ALinkToAHiddenSectionIsRefused()
    {
        var document = Sample(content => content.Column(column =>
        {
            column.Item().ShowWhen(_ => false).Section("a").Height(10);
            column.Item().Link("a").Width(10).Height(10);
        }));

        var error = Assert.Throws<LayoutException>(document.ToBytes);
        Assert.Equal("Page 1 > Content > Column > Item 2 > Link: no section named 'a' is drawn in the document.", error.Message);
    }

    // The page's one link covers each of the words named, and no other word.
    private static PdfLinkAnnotation AssertCoversOnly(string path, string[] linked)
    {
        var link = Assert.Single(PdfNavigation.Links(path));
        var words = Poppler.Words(path, 1);
        Assert.All(words.Where(word => linked.Contains(word.Text)), word => Assert.True(link.Covers(word, PageHeight), $"{word.Text} at {word.XMin}–{word.XMax} isn't inside {link.Left}–{link.Right}."));
        Assert.All(words.Where(word => !linked.Contains(word.Text)), word => Assert.False(link.Covers(word, PageHeight), word.Text));
        Assert.Equal(linked.Length, words.Count(word => linked.Contains(word.Text)));
        return link;
    }

    // The other order of ShowWhen and Section (P3.6 review, minor 5).
    [Fact]
    public void ALinkToASectionWhoseChildIsHiddenIsRefused()
    {
        var document = Sample(content => content.Column(column =>
        {
            column.Item().Section("b").ShowWhen(_ => false).Height(10);
            column.Item().Link("b").Width(10).Height(10);
        }));

        var error = Assert.Throws<LayoutException>(document.ToBytes);
        Assert.Equal("Page 1 > Content > Column > Item 2 > Link: no section named 'b' is drawn in the document.", error.Message);
    }

    private static void AssertArea(PdfLinkAnnotation link, int page, double left, double bottom, double right, double top)
    {
        Assert.Equal(page, link.Page);
        Assert.Equal(left, link.Left, 0.001);
        Assert.Equal(bottom, link.Bottom, 0.001);
        Assert.Equal(right, link.Right, 0.001);
        Assert.Equal(top, link.Top, 0.001);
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
