using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Fluent;
using Maviray.Pdf.Tests.Text;

namespace Maviray.Pdf.Tests.Skill;

/// <summary>
/// Statements of the skill's pages that no sample shows: each is on its page, and the library does what it says, or the
/// licence says the same.
/// </summary>
public sealed class SkillStatementsTests
{
    private const string Layout = "references/layout.md";
    private const string Installing = "references/installing.md";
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

    [Fact]
    public void APageComponentInTheContentNeverSplits()
    {
        AssertOnPage(
            Layout,
            "In the flow of the content, an `IPageComponent` stands on one page: it moves to the next one whole when it doesn't fit, "
            + "and throws if it is taller than a page. Put a long block into an `IComponent`, which splits.");

        Assert.Equal(["Before", "Start End"], Drawn(column => column.Item().Component((IPageComponent)new TallBlock(300))));
        Assert.Equal(["Before Start", "End"], Drawn(column => column.Item().Component((IComponent)new TallBlock(300))));
        Assert.Throws<LayoutException>(() => Drawn(column => column.Item().Component((IPageComponent)new TallBlock(600))));

        static IReadOnlyList<string> Drawn(Action<ColumnBuilder> block) =>
            SampleDocument.Pages(SampleDocument.SaveContent(container => container.Column(column =>
            {
                column.Item().Height(300).Text("Before");
                block(column);
            })));
    }

    [Fact]
    public void TheLibraryHasNoBarcodes()
    {
        AssertOnPage(
            SkillPages.Main,
            "It has no barcodes or QR codes: make one with another library, and place it as an image or draw it with `Canvas`.");

        Assert.DoesNotContain(
            ApiPage.Packages.SelectMany(PublicApiTests.ListingOf),
            line => Regex.IsMatch(line, "Barcode|QrCode", RegexOptions.IgnoreCase));
    }

    [Fact]
    public void ACellStyleIsAMethodAroundTheCell()
    {
        AssertOnPage(SkillPages.Main, "| `table.Cell().Element(CellStyle)` | `CellStyle(table.Cell())` |");

        var path = SampleDocument.SaveContent(container => container.Table(table =>
        {
            table.Columns(columns => columns.Fixed(100));
            CellStyle(table.Cell()).Text("Styled");
        }));

        Assert.Equal(40 + 25, SampleDocument.LeftOf(path, "Styled"), 1.0);

        static IContainer CellStyle(IContainer cell) => cell.PaddingLeft(25);
    }

    [Fact]
    public void AWeightNeedsAFileOfItsOwn()
    {
        AssertOnPage(SkillPages.Main, "| `SemiBold()` | `Weight(FontWeight.SemiBold)`, if the font has a file of that weight |");

        var faults = new List<Diagnostic>();
        SampleDocument.Save(document =>
        {
            document.Settings(settings => settings.OnDiagnostic(faults.Add));
            document.Page(page => page.Content().Text("Hello").Weight(FontWeight.SemiBold));
        });

        Assert.Equal(DiagnosticKind.FontFaceSubstituted, Assert.Single(faults).Kind);
    }

    [Fact]
    public void TheLicencesTermsAreSummed()
    {
        var licence = Joined(File.ReadAllText(RepositoryFiles.PathOf("LICENSE")));

        Assert.Contains(
            "reaches the Revenue Threshold while You use the Software under section 2, You may continue under section 2 for 90 days "
            + "after the end of that financial year.",
            licence,
            StringComparison.Ordinal);
        AssertOnPage(
            Installing,
            "An organisation that already uses the library free of charge when its revenue reaches the limit may go on for 90 days "
            + "after the end of that financial year. After that, it needs a commercial licence.");

        Assert.Contains("On request, and at most once a year, You will confirm Your eligibility", licence, StringComparison.Ordinal);
        AssertOnPage(Installing, "Maviray may ask, at most once a year, for a confirmation in writing that the free use applies.");
    }

    [Fact]
    public void TheLoginsVariableIsNamedAfterTheSource()
    {
        var page = Page(Installing);
        var source = Regex.Match(page, "<add key=\"(?<name>\\w+)\" value=\"https://nuget.pkg.github.com/Maviray/").Groups["name"].Value;
        var variables = Regex.Matches(page, @"NuGetPackageSourceCredentials_(?<name>\w*)").Select(match => match.Groups["name"].Value);

        Assert.Contains("RUN --mount=type=secret,id=maviray,env=NuGetPackageSourceCredentials_", page, StringComparison.Ordinal);
        Assert.Contains("docker build --secret id=maviray,env=NuGetPackageSourceCredentials_", page, StringComparison.Ordinal);
        Assert.All(variables, name => Assert.Equal(source, name));
        AssertOnPage(Installing, "Give `dotnet publish` the option `--no-restore`, or it restores again, without the login.");
    }

    [Fact]
    public void FontFilesAreFoundBesideTheApplication()
    {
        const string Text = "references/text.md";
        AssertOnPage(Text, "<None Update=\"fonts/**\" CopyToOutputDirectory=\"PreserveNewest\" />");
        AssertOnPage(Text, "`Path.Combine(AppContext.BaseDirectory, \"fonts\", \"CompanySans-Regular.ttf\")`");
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

    private static string Page(string path) => Joined(SkillPages.Text(path));

    // The text with its lines joined.
    private static string Joined(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    // A box of this height, as a component of either kind.
    private sealed class TallBlock(double height) : IComponent, IPageComponent
    {
        public void Compose(IContainer container) => container.Column(column =>
        {
            column.Item().Height(20).Text("Start");
            column.Item().Height(height - 40);
            column.Item().Height(20).Text("End");
        });

        public void Compose(IContainer container, PageInfo page) => Compose(container);
    }
}
