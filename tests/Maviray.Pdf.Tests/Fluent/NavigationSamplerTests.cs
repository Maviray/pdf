using System.Globalization;
using Maviray.Pdf.Tests.Invoice;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// The navigation sampler of RG-02 (P3 links, bookmarks, contents and page numbering spec; P3.10 plan, rulings 1 to 3),
// in PDF/A-2b, on A5 pages with margins of 36, in Noto Sans at 11 pt.
// - Front matter, i to iii: a title page, then a contents page that runs onto a second page.
// - The body, 1 to 6: headings on four levels, one chained with a section; span links to sections before and after
//   them, over a line break and over a page break; PageNumberOf forward and back; web links, one to a non-ASCII host
//   and path; a box that links to a section, around words that link to the web; a linked image and a linked table cell.
// - The appendix, A, then B, in a second set that continues it.
// No link touches punctuation, since pdftotext keeps a word's punctuation with it (ruling 2).
public sealed class NavigationSamplerTests
{
    // A5's height, 210 mm.
    private const double PageHeight = 595.2756;

    // The footer's words start 544.9 pt from the top, and the content's last line 531.1 pt.
    private const double FooterTop = 540;

    // poppler boxes a word from Noto Sans's ascent to its descent, 1,069 and 293 units of 1,000: 1.362 em. A line, 1.25 em
    // tall, is centred on that box, so the line's top lies below the box's top by half the difference.
    private const double BoxEm = 1.362;
    private const double LineEm = 1.25;

    private const string Repeated = "This linked sentence runs on until it crosses onto the next page.";
    private const string RunsOn = "until it crosses onto the next page. This linked sentence runs on";

    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();
    private static readonly Color Blue = Color.FromHex("#1A4F9C");
    private static readonly Color Pale = Color.FromHex("#E8EEF7");

    private static readonly string[] Labels = ["i", "ii", "iii", "1", "2", "3", "4", "5", "6", "A", "B"];

    // Every link but the contents', in /Annots order, page by page: its page, its target, and the words its area covers
    // (ruling 3, check 2).
    private static readonly (int Page, string Target, string Words)[] Links =
    [
        (4, "terms", "payment terms"),
        (4, "terms", "3"),
        (4, "glossary", "the glossary"),
        (4, "https://example.com/", "our website"),
        (4, "mailto:info@example.com", "info@example.com"),
        (4, "https://xn--bcher-kva.example/stra%C3%9Fe", "b\u00FCcher.example"),
        (4, "terms", "they run over more than one line of"),
        (4, "terms", "this paragraph, so the link has an area on each line"),
        (4, "intro", "This box links to the introduction. These words link to the web inside it"),
        (4, "https://example.com/inner", "These words link to the web"),
        (4, "glossary", "This linked sentence runs"),
        (4, "glossary", "on until it crosses onto the next page. This linked sentence runs on"),
        (4, "glossary", RunsOn),
        (4, "glossary", RunsOn),
        (4, "glossary", RunsOn),
        (5, "glossary", RunsOn),
        (5, "glossary", RunsOn),
        (5, "glossary", RunsOn),
        (5, "glossary", "until it crosses onto the next page."),
        (6, "intro", "the introduction"),
        (6, "https://example.com/logo", ""),
        (6, "glossary", "the glossary"),
        (11, "terms", "payment terms"),
    ];

    // The links on containers, whose areas are their children's (LK-02), not a span's on a line: the box, the image and the
    // table cell.
    private static readonly (int Page, string Target)[] Containers = [(4, "intro"), (6, "https://example.com/logo"), (6, "glossary")];

    [Fact]
    public void TheNavigationSamplerPassesItsChecks()
    {
        var diagnostics = new List<Diagnostic>();
        var headings = new List<(string Title, int Level)>();
        var bytes = Sampler(diagnostics, headings).ToBytes();
        var path = GeneratedFiles.Save(bytes);

        // 1. The file: qpdf and veraPDF pass it, and it is the same when built again. It sets out to raise no diagnostic.
        Qpdf.Check(path);
        VeraPdf.Check(path, "2b");
        Assert.Equal("11", Poppler.Info(path)["Pages"]);
        Assert.Empty(diagnostics);
        Assert.Equal(bytes, Sampler([], []).ToBytes());

        var words = Enumerable.Range(1, Labels.Length).Select(page => Poppler.Words(path, page)).ToArray();
        var links = PdfNavigation.Links(path);
        var outline = PdfNavigation.Outline(path);
        var destinations = PdfNavigation.Destinations(path);

        CheckLinks(links, words);
        CheckContents(links, words, outline, destinations);
        CheckPlaces(outline, destinations, words);
        CheckOutline(outline, headings);
        CheckLabels(path, words, destinations);

        // 7. Its renders against the approved ones (VR-01).
        Renders.Check(path, "navigation-sampler", Renderer.Poppler, Renderer.Pdfium);
    }

    [Fact]
    public void TheNavigationSamplerWithObjectStreamsPassesItsChecks()
    {
        var plainPath = GeneratedFiles.SaveAs(Sampler([], []).ToBytes(), "-without.pdf");
        var packed = Sampler([], [], objectStreams: true).ToBytes();

        ObjectStreamsCheck.Check(plainPath, packed, [Renderer.Poppler, Renderer.Pdfium], "2b");
        Assert.Equal(packed, Sampler([], [], objectStreams: true).ToBytes());
    }

    // 2. Every link but the contents' covers its words and no others, and none has a border (LK-02, LK-04). Each span
    // link's area runs from its first word's left edge to its last word's right edge, so an area too wide fails, though it
    // covers no other whole word (the P3.10 review's minor 1). The box's link comes before the web link inside it, whose
    // area lies within the box's.
    private static void CheckLinks(IReadOnlyList<PdfLinkAnnotation> links, IReadOnlyList<PdfWord>[] words)
    {
        Assert.All(links, link =>
        {
            Assert.Equal([0, 0, 0], link.Dictionary.GetProperty("/Border").EnumerateArray().Select(value => value.GetInt32()));
            Assert.Equal(4, link.Dictionary.GetProperty("/F").GetInt32());
        });

        var body = links.Where(link => link.Page > 3).Select(link => (link.Page, link.Uri ?? link.Dest!, string.Join(' ', Covered(link, words))));
        Assert.Equal(Links, body);

        foreach (var link in links.Where(link => link.Page > 3 && !Containers.Contains((link.Page, link.Uri ?? link.Dest!))))
        {
            var covered = words[link.Page - 1].Where(word => link.Covers(word, PageHeight)).ToList();
            Assert.NotEmpty(covered);
            var (left, right) = (covered.Min(word => word.XMin), covered.Max(word => word.XMax));
            Assert.True(
                Math.Abs(link.Left - left) <= 0.5 && Math.Abs(link.Right - right) <= 0.5,
                string.Create(CultureInfo.InvariantCulture, $"The link to {link.Uri ?? link.Dest} on page {link.Page} runs from {link.Left} to {link.Right}, and its words from {left} to {right}."));
        }

        var outer = Assert.Single(links, link => link.Page == 4 && link.Dest == "intro");
        var inner = Assert.Single(links, link => link.Uri == "https://example.com/inner");
        Assert.True(
            inner.Left >= outer.Left && inner.Right <= outer.Right && inner.Bottom >= outer.Bottom && inner.Top <= outer.Top,
            string.Create(CultureInfo.InvariantCulture, $"The web link's area [{inner.Left}, {inner.Bottom}, {inner.Right}, {inner.Top}] isn't inside the box's [{outer.Left}, {outer.Bottom}, {outer.Right}, {outer.Top}]."));
    }

    // 3. Pages ii and iii hold one link for each contents entry, in the outline's order without the level-4 heading. Each
    // covers its title, its leader and the label of its heading's page, and leads where its heading's bookmark does.
    private static void CheckContents(IReadOnlyList<PdfLinkAnnotation> links, IReadOnlyList<PdfWord>[] words, IReadOnlyList<PdfOutlineItem> outline, IReadOnlyList<PdfNamedDestination> destinations)
    {
        var entries = links.Where(link => link.Page <= 3).ToList();
        Assert.Equal([27, 18], new[] { 2, 3 }.Select(page => entries.Count(entry => entry.Page == page)));
        var listed = outline.Where(item => item.Depth < 3).ToList();
        Assert.Equal(listed.Count, entries.Count);
        for (var i = 0; i < entries.Count; i++)
        {
            var (entry, heading) = (entries[i], listed[i]);
            var covered = Covered(entry, words);
            var title = Words(heading.Title);
            Assert.True(covered.Count > title.Length + 1, $"Entry {i + 1}, '{heading.Title}', covers '{string.Join(' ', covered)}'.");
            Assert.Equal(title, covered[..title.Length]);
            Assert.All(covered[title.Length..^1], dot => Assert.Equal(".", dot));
            Assert.Equal(Labels[Place(heading, destinations).Page - 1], covered[^1]);
            if (heading.Dest is { } name)
            {
                Assert.Equal(name, entry.Dest);
            }
            else
            {
                Assert.Equal(heading.Page, entry.DestPage);
                Assert.Equal(heading.Top, entry.DestTop!.Value, 0.001);
            }
        }
    }

    // 4. Each bookmark, and each named destination, leads to the page of its target, at its top within 1 pt: the line that
    // starts within 1 pt of it reads as the bookmark's title, or the destination's text. Another heading on the page that
    // starts with the same word doesn't pass (the P3.10 review's Important 1).
    private static void CheckPlaces(IReadOnlyList<PdfOutlineItem> outline, IReadOnlyList<PdfNamedDestination> destinations, IReadOnlyList<PdfWord>[] words)
    {
        foreach (var item in outline)
        {
            var (page, top) = Place(item, destinations);
            AssertLineAt(words, page, top, item.Title, $"The bookmark '{item.Title}'");
        }

        Assert.Equal(["glossary", "intro", "terms"], destinations.Select(destination => destination.Name));
        foreach (var (name, text) in new[] { ("intro", "This sampler"), ("terms", "Payment terms"), ("glossary", "Bookmark: an entry") })
        {
            var destination = destinations.Single(destination => destination.Name == name);
            AssertLineAt(words, destination.Page, destination.Top, text, $"The destination '{name}'");
        }
    }

    // 5. The outline is the sampler's headings, in order, each nested one level deeper than its level's top (BK-02).
    private static void CheckOutline(IReadOnlyList<PdfOutlineItem> outline, List<(string Title, int Level)> headings)
    {
        Assert.Equal(46, headings.Count);
        Assert.Equal(headings.Select(heading => (heading.Title, heading.Level - 1)), outline.Select(item => (item.Title, item.Depth)));
    }

    // 6. The viewer's labels are the numbers the pages print (PN-02, PN-03).
    private static void CheckLabels(string path, IReadOnlyList<PdfWord>[] words, IReadOnlyList<PdfNamedDestination> destinations)
    {
        Assert.Equal(Labels, Pdfium.PageLabels(path));
        var nums = PdfNavigation.Catalog(path).GetProperty("/PageLabels").GetProperty("/Nums").EnumerateArray().ToList();
        var ranges = Enumerable.Range(0, nums.Count / 2).Select(i =>
        {
            var range = nums[(2 * i) + 1];
            return (nums[2 * i].GetInt32(), range.GetProperty("/S").GetString(), range.TryGetProperty("/St", out _));
        });
        Assert.Equal([(0, "/r", false), (3, "/D", false), (9, "/A", false)], ranges);

        for (var page = 1; page <= Labels.Length; page++)
        {
            var label = Labels[page - 1];
            var footer = string.Join(' ', words[page - 1].Where(word => word.YMin > FooterTop).Select(word => word.Text));
            Assert.Equal(page is >= 4 and <= 9 ? $"Page {label} of 6" : label, footer);
        }

        // The PageNumberOf spans without a link show their sections' labels, a decimal one on page B too (PN-02). Check 2
        // reads the linked one (the P3.10 review's minor 4).
        string LabelOf(string name) => Labels[destinations.Single(destination => destination.Name == name).Page - 1];
        AssertHasLine(words, 6, $"Back to the introduction on page {LabelOf("intro")}");
        AssertHasLine(words, 11, $"The payment terms are on page {LabelOf("terms")}");
    }

    // A bookmark's place: its own page and top, or its named destination's.
    private static (int Page, double Top) Place(PdfOutlineItem item, IReadOnlyList<PdfNamedDestination> destinations)
    {
        if (item.Dest is not { } name)
        {
            return (item.Page, item.Top);
        }

        var destination = destinations.Single(destination => destination.Name == name);
        return (destination.Page, destination.Top);
    }

    // The line whose top lies within 1 pt of top, on its page, is text, starts with it, or, for a title that wraps, is its
    // first line.
    private static void AssertLineAt(IReadOnlyList<PdfWord>[] words, int page, double top, string text, string what)
    {
        Assert.InRange(page, 1, words.Length);
        var line = string.Join(' ', words[page - 1].Where(word => Math.Abs(LineTop(word) - top) <= 1).OrderBy(word => word.XMin).Select(word => word.Text));
        Assert.True(
            line == text || line.StartsWith(text + " ", StringComparison.Ordinal) || text.StartsWith(line + " ", StringComparison.Ordinal),
            string.Create(CultureInfo.InvariantCulture, $"{what} is at {top} on page {page}, where the line reads '{line}'."));
    }

    // One of the page's lines, its words grouped by their tops and read from the left, is text.
    private static void AssertHasLine(IReadOnlyList<PdfWord>[] words, int page, string text)
    {
        var lines = words[page - 1].GroupBy(word => Math.Round(word.YMin, 1)).Select(line => string.Join(' ', line.OrderBy(word => word.XMin).Select(word => word.Text)));
        Assert.Contains(text, lines);
    }

    // The top of the line a word is on, from the page's bottom.
    private static double LineTop(PdfWord word)
    {
        var box = word.YMax - word.YMin;
        return PageHeight - word.YMin - (box * (1 - (LineEm / BoxEm)) / 2);
    }

    // The words on a link's page that its area covers, as pdftotext places them.
    private static List<string> Covered(PdfLinkAnnotation link, IReadOnlyList<PdfWord>[] words) =>
        [.. words[link.Page - 1].Where(word => link.Covers(word, PageHeight)).Select(word => word.Text)];

    private static string[] Words(string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>The sampler. Its diagnostics are added to <paramref name="diagnostics"/>, and its headings to <paramref name="headings"/>.</summary>
    private static Document Sampler(List<Diagnostic> diagnostics, List<(string Title, int Level)> headings, bool objectStreams = false) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Deterministic().ObjectStreams(objectStreams).Conformance(PdfConformance.PdfA2b).OnDiagnostic(diagnostics.Add));

        // Front matter, i to iii.
        document.Page(page =>
        {
            Setup(page);
            page.PageNumbers(NumberFormat.LowerRoman);
            page.Content().Column(column =>
            {
                column.Item().PaddingTop(160).Text("Navigation sampler").FontSize(24).Bold();
                column.Item().PaddingTop(8).Text("Links, bookmarks, a contents page and page labels");
                column.Item().PageBreak();
                headings.Add(("Contents", 1));
                column.Item().Heading("Contents").Text("Contents").FontSize(18).Bold();
                column.Item().PaddingTop(8).TableOfContents(toc => toc.Level(1, style => style.Bold()).Spacing(3));
            });
            page.Footer().AlignCenter().Text(text => text.PageNumber());
        });

        // The body, 1 to 6.
        document.Page(page =>
        {
            Setup(page);
            page.PageNumbers(NumberFormat.Decimal);
            page.Content().Column(column =>
            {
                column.Spacing(6);
                Heading(column, headings, "Introduction", 1);
                column.Item().Section("intro").Text(text =>
                {
                    text.Span("This sampler checks links, bookmarks, a contents page and page labels. The ");
                    Linked(text.Span("payment terms").Link("terms"));
                    text.Span(" are on page ");
                    Linked(text.PageNumberOf("terms").Link("terms"));
                    text.Span(" and ");
                    Linked(text.Span("the glossary").Link("glossary"));
                    text.Span(" is in the appendix.");
                });
                Heading(column, headings, "Web links", 2);
                column.Item().Text(text =>
                {
                    text.Span("Visit ");
                    Linked(text.Span("our website").Hyperlink("https://example.com/"));
                    text.Span(" or write to ");
                    Linked(text.Span("info@example.com").Hyperlink("mailto:info@example.com"));
                    text.Span(" or order from ");
                    Linked(text.Span("b\u00FCcher.example").Hyperlink("https://b\u00FCcher.example/stra\u00DFe"));
                    text.Span(" today");
                });
                Heading(column, headings, "A link over two lines", 2);
                column.Item().Text(text =>
                {
                    text.Span("The next words are one link: ");
                    Linked(text.Span("they run over more than one line of this paragraph, so the link has an area on each line").Link("terms"));
                    text.Span(" and none on the words around it");
                });
                Heading(column, headings, "A level-three heading", 3);
                column.Item().Text("A heading on the third level is in the contents, indented twice.");
                Heading(column, headings, "A note on level four", 4);
                column.Item().Text("A heading on the fourth level makes a bookmark, and no entry in the contents.");
                Heading(column, headings, "A heading whose title is too long for one line of the contents page, so its entry wraps", 2);
                column.Item().Text("Its entry's dot leader and page number follow the title's last line.");
                Heading(column, headings, "Overlapping links", 2);
                column.Item().Link("intro").Background(Pale).Padding(6).Text(text =>
                {
                    text.Span("This box links to the introduction. ");
                    Linked(text.Span("These words link to the web").Hyperlink("https://example.com/inner"));
                    text.Span(" inside it");
                });
                Heading(column, headings, "A link over a page break", 2);
                column.Item().Text(text =>
                {
                    text.Orphans(1);
                    text.Widows(1);
                    text.Span("Filler text sets the stage before the link. ");
                    Linked(text.Span(string.Join(' ', Enumerable.Repeat(Repeated, 8))).Link("glossary"));
                    text.Span(" and then the paragraph ends");
                });

                column.Item().PageBreak();
                headings.Add(("Payment terms", 1));
                column.Item().Section("terms").Heading("Payment terms").Text("Payment terms").FontSize(16).Bold();
                column.Item().Text(text =>
                {
                    text.Span("Back to ");
                    Linked(text.Span("the introduction").Link("intro"));
                    text.Span(" on page ");
                    text.PageNumberOf("intro");
                });
                Heading(column, headings, "Due dates", 2);
                column.Item().Text("An invoice is due 30 days after its date.");
                Heading(column, headings, "Early payment", 3);
                column.Item().Text("Paid within 10 days, it earns a discount of 2 per cent.");
                Heading(column, headings, "Late payment", 3);
                column.Item().Text("Paid late, it carries interest.");
                Heading(column, headings, "Methods", 2);
                column.Item().Text("Pay by transfer, or by card.");
                Heading(column, headings, "A linked image", 2);
                column.Item().Width(90).Hyperlink("https://example.com/logo").Image(InvoiceLogo.Png());
                Heading(column, headings, "A linked table cell", 2);
                column.Item().Table(table =>
                {
                    table.Columns(columns => columns.Flex().Flex());
                    table.Cell().Border(0.5, Color.Black).Padding(4).Text("See the appendix:");
                    Linked(table.Cell().Link("glossary").Border(0.5, Color.Black).Padding(4).Text("the glossary"));
                });

                // Headings enough for the contents to run onto a second page.
                column.Item().PageBreak();
                foreach (var chapter in new[] { "Delivery", "Returns", "Support", "Privacy" })
                {
                    Heading(column, headings, chapter, 1);
                    column.Item().Text($"This chapter holds headings for the contents page, about {chapter.ToLowerInvariant()}.");
                    for (var part = 1; part <= 3; part++)
                    {
                        Heading(column, headings, $"{chapter}, part {part}", 2);
                        column.Item().Text("A paragraph under the heading.");
                        Heading(column, headings, $"{chapter}, part {part}, detail", 3);
                        column.Item().Text("A paragraph under the detail.");
                    }
                }
            });
            page.Footer().AlignCenter().Text(text =>
            {
                text.Span("Page ");
                text.PageNumber();
                text.Span(" of ");
                text.PageCount();
            });
        });

        // The appendix, A, then B, in a set that continues it.
        document.Page(page =>
        {
            Setup(page);
            page.PageNumbers(NumberFormat.UpperLetters);
            page.Content().Column(column =>
            {
                column.Spacing(6);
                Heading(column, headings, "Appendix: glossary", 1);
                column.Item().Section("glossary").Text("Bookmark: an entry in the viewer's bookmarks panel. Page label: the number a viewer shows in its page box.");
            });
            page.Footer().AlignCenter().Text(text => text.PageNumber());
        });
        document.Page(page =>
        {
            Setup(page);
            page.Content().Column(column =>
            {
                column.Spacing(6);
                Heading(column, headings, "Appendix: addresses", 1);
                column.Item().Text(text =>
                {
                    text.Span("The ");
                    Linked(text.Span("payment terms").Link("terms"));
                    text.Span(" are on page ");
                    text.PageNumberOf("terms");
                });
            });
            page.Footer().AlignCenter().Text(text => text.PageNumber());
        });
    });

    private static void Setup(PageBuilder page)
    {
        page.Size(PageSize.A5);
        page.Margin(36);
        page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(11).LineHeight(1.25));
    }

    /// <summary>A heading on <paramref name="level"/>, in its size, which <paramref name="headings"/> records.</summary>
    private static void Heading(ColumnBuilder column, List<(string Title, int Level)> headings, string title, int level)
    {
        headings.Add((title, level));
        column.Item().Heading(title, level).Text(title).FontSize(level switch { 1 => 16, 2 => 13, 3 => 11.5, _ => 11 }).Bold();
    }

    /// <summary>A link's look: blue and underlined.</summary>
    private static void Linked(TextSpanBuilder span) => span.FontColor(Blue).Underline();
}
