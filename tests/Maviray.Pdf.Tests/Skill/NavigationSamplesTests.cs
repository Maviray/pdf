using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Skill;

// The samples of the skill's page on links, bookmarks, contents and page numbers, and what the page says about them.
public sealed class NavigationSamplesTests
{
    [Fact]
    public void LinksLeadToPlacesAndAddresses()
    {
        var path = SampleDocument.SaveContent(container =>
        {
            // skill begin: links
            container.Column(column =>
            {
                column.Item().Text(text =>
                {
                    text.Span("The terms are on page ");
                    text.PageNumberOf("terms").Link("terms");
                    text.Span(", and on ");
                    text.Span("our website").Underline().Hyperlink("https://example.com/terms");
                    text.Span(".");
                });
                column.Item().PageBreak();
                column.Item().Section("terms").Text("Terms and conditions");
            });
            // skill end: links
        });

        Assert.Equal("The terms are on page 2, and on our website.", SampleDocument.Pages(path)[0]);
        Assert.Equal(
            [("terms", null), (null, "https://example.com/terms")],
            PdfNavigation.Links(path).Select(link => (link.Dest, link.Uri)));
        Assert.Equal([("terms", 2)], PdfNavigation.Destinations(path).Select(place => (place.Name, place.Page)));
    }

    [Fact]
    public void HeadingsMakeTheBookmarksAndTheContents()
    {
        FontRegistry.Default.RegisterNotoSans();
        (string Title, string[] Sections)[] chapters = [("Setting up", ["Unpacking", "Connecting"]), ("Daily use", ["Starting"])];

        // skill begin: contents
        var manual = Document.Create(document => document.Page(page =>
        {
            page.Margin(50);
            page.Content().Column(column =>
            {
                column.Item().Text("Contents").FontSize(18).Bold();
                column.Item().TableOfContents(contents => contents.Level(1, style => style.Bold()));

                foreach (var (title, sections) in chapters)
                {
                    column.Item().PageBreak();
                    column.Item().Heading(title).Text(title).FontSize(18).Bold();
                    foreach (var section in sections)
                    {
                        column.Item().Heading(section, level: 2).Text(section).FontSize(14).Bold();
                        column.Item().Text("...");
                    }
                }
            });
        }));
        // skill end: contents

        var path = GeneratedFiles.Save(manual.ToBytes());
        Qpdf.Check(path);
        Assert.Equal(
            [("Setting up", 0, 2), ("Unpacking", 1, 2), ("Connecting", 1, 2), ("Daily use", 0, 3), ("Starting", 1, 3)],
            PdfNavigation.Outline(path).Select(item => (item.Title, item.Depth, item.Page)));
        Assert.Matches(
            @"^Contents Setting up[ .]+2 Unpacking[ .]+2 Connecting[ .]+2 Daily use[ .]+3 Starting[ .]+3$",
            SampleDocument.Pages(path)[0]);
        Assert.Equal(5, PdfNavigation.Links(path).Count);
    }

    [Fact]
    public void TheFrontMatterIsNumberedInRomanNumerals()
    {
        FontRegistry.Default.RegisterNotoSans();
        // skill begin: page-numbers
        var report = Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Margin(50);
                page.PageNumbers(NumberFormat.LowerRoman);
                page.Content().TableOfContents();
                page.Footer().AlignCenter().Text(text => text.PageNumber());
            });

            document.Page(page =>
            {
                page.Margin(50);
                page.PageNumbers(NumberFormat.Decimal);
                page.Content().Heading("Results").Text("Results");
                page.Footer().AlignCenter().Text(text =>
                {
                    text.PageNumber();
                    text.Span(" of ");
                    text.PageCount();
                });
            });
        });
        // skill end: page-numbers

        var path = GeneratedFiles.Save(report.ToBytes());
        Qpdf.Check(path);
        var pages = SampleDocument.Pages(path);
        Assert.Matches(@"^Results[ .]+1 i$", pages[0]);
        Assert.Equal("Results 1 of 1", pages[1]);
        Assert.Equal(["i", "1"], Pdfium.PageLabels(path));
    }
}
