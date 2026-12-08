using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Page numbering (spec NV-01, PN-01, PN-02): page sets that restart the numbers, in a format, and what the spans and
// PageInfo show within each run, read back through poppler. Each page draws "Body", and its footer the numbers.
public sealed class PageNumbersDocumentTests
{
    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    [Fact]
    public void PageNumbersRestartInTheirFormat()
    {
        var path = Save(document =>
        {
            Pages(document, 2, page => page.PageNumbers(NumberFormat.LowerRoman), Number);
            Pages(document, 3, page => page.PageNumbers(NumberFormat.Decimal), Number);
        });

        Assert.Equal(["i", "ii", "1", "2", "3"], Footers(path, 5));
    }

    [Fact]
    public void ASetWithoutPageNumbersContinuesTheRunBeforeIt()
    {
        var path = Save(document =>
        {
            Pages(document, 2, page => page.PageNumbers(NumberFormat.UpperLetters), Number);
            Pages(document, 2, null, Number);
        });

        Assert.Equal(["A", "B", "C", "D"], Footers(path, 4));
    }

    [Fact]
    public void AFirstSetWithoutPageNumbersIsDecimalFromOne()
    {
        var path = Save(document =>
        {
            Pages(document, 2, null, Number);
            Pages(document, 2, page => page.PageNumbers(NumberFormat.LowerRoman, 5), Number);
        });

        Assert.Equal(["1", "2", "v", "vi"], Footers(path, 4));
    }

    // Review Focus 2.
    [Fact]
    public void ARestartInTheSameFormatStartsAgain()
    {
        var path = Save(document =>
        {
            Pages(document, 2, page => page.PageNumbers(NumberFormat.Decimal), Number);
            Pages(document, 2, page => page.PageNumbers(NumberFormat.Decimal), Number);
        });

        Assert.Equal(["1", "2", "1", "2"], Footers(path, 4));
    }

    [Fact]
    public void AStartOtherThanOneOffsetsTheRun()
    {
        var path = Save(document => Pages(document, 2, page => page.PageNumbers(NumberFormat.Decimal, 10), NumberOfCount("/")));

        Assert.Equal(["10 / 11", "11 / 11"], Footers(path, 2));
    }

    // Review Focus 3: the front matter's count is its own last number, not the document's.
    [Fact]
    public void APageCountShowsItsRunsLastNumber()
    {
        var path = Save(document =>
        {
            Pages(document, 2, page => page.PageNumbers(NumberFormat.LowerRoman), NumberOfCount("of"));
            Pages(document, 3, page => page.PageNumbers(NumberFormat.Decimal), NumberOfCount("of"));
        });

        Assert.Equal(["i of ii", "ii of ii", "1 of 3", "2 of 3", "3 of 3"], Footers(path, 5));
    }

    // The front matter's run takes in the set after it, which doesn't restart, so its count is that set's last page.
    [Fact]
    public void APageCountCountsTheSetsItsRunContinuesInto()
    {
        var path = Save(document =>
        {
            Pages(document, 2, page => page.PageNumbers(NumberFormat.LowerRoman), NumberOfCount("of"));
            Pages(document, 1, null, NumberOfCount("of"));
            Pages(document, 2, page => page.PageNumbers(NumberFormat.Decimal), NumberOfCount("of"));
        });

        Assert.Equal(["i of iii", "ii of iii", "iii of iii", "1 of 2", "2 of 2"], Footers(path, 5));
    }

    [Fact]
    public void PageInfoCountsWithinTheRun()
    {
        var path = Save(document =>
        {
            Pages(document, 2, page => page.PageNumbers(NumberFormat.LowerRoman), footer => footer.Component(new NumberAndCount()));
            Pages(document, 3, page => page.PageNumbers(NumberFormat.Decimal), footer => footer.Component(new NumberAndCount()));
        });

        Assert.Equal(["1/2", "2/2", "1/3", "2/3", "3/3"], Footers(path, 5));
    }

    [Fact]
    public void ARomanNumberPastThreeThousandNineHundredNinetyNineThrows()
    {
        var error = Assert.Throws<LayoutException>(() =>
            Sample(document => Pages(document, 2, page => page.PageNumbers(NumberFormat.UpperRoman, 3999), Number)).ToBytes());

        Assert.Equal("Page 2: the page would be number 4000, and Roman numerals end at 3999.", error.Message);
        Assert.Equal("Page 2", error.ElementPath);
    }

    // PN-04. The footer shows no number: in letters, 3,999 is 154 of them.
    [Fact]
    public void ALetterNumberPastThreeThousandNineHundredNinetyNineThrows()
    {
        var error = Assert.Throws<LayoutException>(() =>
            Sample(document => Pages(document, 2, page => page.PageNumbers(NumberFormat.UpperLetters, 3999), footer => footer.Text("Foot"))).ToBytes());

        Assert.Equal("Page 2: the page would be number 4000, and letters end at 3999.", error.Message);
        Assert.Equal("Page 2", error.ElementPath);
    }

    [Fact]
    public void ANumberPastTheLargestThrows()
    {
        var error = Assert.Throws<LayoutException>(() =>
            Sample(document => Pages(document, 2, page => page.PageNumbers(NumberFormat.Decimal, int.MaxValue), Number)).ToBytes());

        Assert.Equal("Page 2: the page would be number 2147483648, past the largest page number, 2147483647.", error.Message);
    }

    [Fact]
    public void PageNumbersArgumentsAreCheckedAtTheCall()
    {
        Throws(page => page.PageNumbers(NumberFormat.Decimal, 0), "start", "A page number starts at 1 or more.");
        Throws(page => page.PageNumbers((NumberFormat)5), "format", "The number format isn't a defined value.");

        static void Throws(Action<PageBuilder> configure, string paramName, string message)
        {
            var error = Assert.Throws<ArgumentOutOfRangeException>(() => Sample(document => document.Page(configure)).ToBytes());
            Assert.Equal(paramName, error.ParamName);
            Assert.StartsWith(message, error.Message, StringComparison.Ordinal);
        }
    }

    // Review Focus 5: the third page is labelled i, and is page 3 to a diagnostic and a path.
    [Fact]
    public void PathsAndDiagnosticsKeepThePagesPosition()
    {
        var seen = new List<Diagnostic>();
        var document = Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Deterministic().OnDiagnostic(seen.Add));
            Pages(document, 2, null, Number);
            document.Page(page =>
            {
                page.PageNumbers(NumberFormat.LowerRoman);
                page.Content().Text("中");
            });
        });

        Assert.NotEmpty(document.ToBytes());
        var missing = Assert.Single(seen, diagnostic => diagnostic.Kind == DiagnosticKind.MissingGlyph);
        Assert.Equal(3, missing.PageNumber);
        Assert.StartsWith("Page 3 > ", missing.ElementPath, StringComparison.Ordinal);
    }

    private static void Number(IContainer footer) => footer.Text(text => text.PageNumber());

    private static Action<IContainer> NumberOfCount(string between) => footer => footer.Text(text =>
    {
        text.PageNumber();
        text.Span($" {between} ");
        text.PageCount();
    });

    // A page set of `count` pages, each drawing "Body", with the footer `footer`.
    private static void Pages(DocumentBuilder document, int count, Action<PageBuilder>? numbering, Action<IContainer> footer) => document.Page(page =>
    {
        page.Size(300, 300).Margin(20);
        numbering?.Invoke(page);
        page.Content().Column(column =>
        {
            for (var i = 1; i <= count; i++)
            {
                column.Item().Text("Body");
                if (i < count)
                {
                    column.Item().PageBreak();
                }
            }
        });
        footer(page.Footer());
    });

    // Each page's footer: its words other than "Body", joined by spaces.
    private static List<string> Footers(string path, int pages) =>
        [.. Enumerable.Range(1, pages).Select(n => string.Join(' ', Poppler.Words(path, n).Select(word => word.Text).Where(text => text != "Body")))];

    private static string Save(Action<DocumentBuilder> pages, [System.Runtime.CompilerServices.CallerMemberName] string name = "") =>
        GeneratedFiles.Save(Sample(pages).ToBytes(), name: name);

    private static Document Sample(Action<DocumentBuilder> pages) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Deterministic());
        pages(document);
    });

    private sealed class NumberAndCount : IPageComponent
    {
        public void Compose(IContainer container, PageInfo page) => container.Text($"{page.Number}/{page.Count}");
    }
}
