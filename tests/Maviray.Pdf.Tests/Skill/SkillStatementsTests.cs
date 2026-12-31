namespace Maviray.Pdf.Tests.Skill;

/// <summary>Statements of the skill's pages that no sample shows: each is on its page, and the library does what it says.</summary>
public sealed class SkillStatementsTests
{
    private const string Layout = "references/layout.md";
    private const string LongRow = "one two three four five six seven eight";

    [Fact]
    public void TheFirstRowOfAPageSplitsAndALaterOneMovesWhole()
    {
        AssertOnPage(
            Layout,
            "A row that doesn't fit below the rows before it moves to the next page whole. The first row on a page splits instead");

        Assert.Equal(["one two three four", "five six seven eight"], Rows(afterAnother: false, box => box));
        Assert.Equal(["Before", LongRow], Rows(afterAnother: true, box => box));
    }

    [Fact]
    public void AFirstRowCanBeKeptWhole()
    {
        AssertOnPage(Layout, "To keep that one whole too, call `KeepTogether()` in its cells, or `RequireSpace` before the table.");

        Assert.Equal(["", LongRow], Rows(afterAnother: false, box => box.KeepTogether()));
        Assert.Equal(["", LongRow], Rows(afterAnother: false, box => box, table => table.RequireSpace(120)));
    }

    [Fact]
    public void RowsThatASpanJoinsNeverSplit()
    {
        AssertOnPage(Layout, "Rows that a `rowSpan` joins stay on one page, and throw if they are taller than it.");

        Assert.Throws<LayoutException>(() => SampleDocument.SaveContent(container => container.Table(table =>
        {
            table.Columns(columns => columns.Fixed(40).Flex());
            table.Cell(rowSpan: 2).Text("Both");
            table.Cell().Height(300).Text("One");
            table.Cell().Height(300).Text("Two");
        })));
    }

    [Fact]
    public void ThePageCountIsTheNumberOfTheRunsLastPage()
    {
        AssertOnPage(
            "references/navigation.md",
            "are then the number of the run's last page: a page set of two pages that starts at 5 shows \"5 of 6\" and \"6 of 6\"");

        var pages = SampleDocument.Pages(SampleDocument.Save(document => document.Page(page =>
        {
            page.PageNumbers(NumberFormat.Decimal, 5);
            page.Content().Column(column =>
            {
                column.Item().Text(Count);
                column.Item().PageBreak();
                column.Item().Text(Count);
            });
        })));

        Assert.Equal(["5 of 6", "6 of 6"], pages);

        static void Count(TextBuilder text)
        {
            text.PageNumber();
            text.Span(" of ");
            text.PageCount();
        }
    }

    [Fact]
    public void AnAttachmentWithItsOwnDateNeedsNoneOfTheDocument()
    {
        AssertOnPage(
            "references/e-invoices-and-pdf-a.md",
            "in a document that has no date: an e-invoice, or an attachment without a `ModificationDate`.");

        Assert.Throws<InvalidOperationException>(() => Save(file => file));
        Save(file => file.ModificationDate(new DateTimeOffset(2026, 12, 31, 0, 0, 0, TimeSpan.Zero)));

        static void Save(Func<AttachmentBuilder, AttachmentBuilder> date) => SampleDocument.Save(document =>
        {
            document.Settings(settings => settings.Conformance(PdfConformance.PdfA3b).Deterministic());
            document.Attachment("readings.csv", "1;2"u8.ToArray(), file => date(file.MimeType("text/csv")));
            document.Page(page => page.Content().Text("Hello"));
        });
    }

    [Fact]
    public void EveryCallOfAPathIsNamed()
    {
        var calls = typeof(PathBuilder).GetMethods()
            .Where(method => method.ReturnType == typeof(PathBuilder))
            .Select(method => $"`{method.Name}`")
            .Distinct();
        var sentence = Assert.Single(
            Page("references/images-and-drawing.md").Split(". "), found => found.Contains("`Path` takes", StringComparison.Ordinal));

        Assert.All(calls, call => Assert.Contains(call, sentence, StringComparison.Ordinal));
    }

    // The text of each page of a table whose last row has eight lines of 15 points. It starts 60 points above the
    // first page's end, and may have a row of one line before that.
    private static IReadOnlyList<string> Rows(
        bool afterAnother, Func<IContainer, IContainer> cell, Func<IContainer, IContainer>? place = null)
    {
        return SampleDocument.Pages(SampleDocument.Save(document => document.Page(page =>
        {
            page.Size(300, 260);
            page.Margin(30);
            page.DefaultTextStyle(style => style.FontSize(10));
            page.Content().Column(column =>
            {
                column.Item().Height(140);
                (place ?? (table => table))(column.Item()).Table(table =>
                {
                    table.Columns(columns => columns.Flex());
                    if (afterAnother)
                    {
                        table.Cell().Height(15).Text("Before");
                    }

                    cell(table.Cell()).Column(Lines);
                });
            });
        })));
    }

    private static void Lines(ColumnBuilder lines)
    {
        foreach (var word in LongRow.Split(' '))
        {
            lines.Item().Height(15).Text(word);
        }
    }

    private static void AssertOnPage(string path, string sentence) => Assert.Contains(sentence, Page(path), StringComparison.Ordinal);

    // The page's text with its lines joined.
    private static string Page(string path) =>
        string.Join(' ', SkillPages.Text(path).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
