using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Page labels (spec PN-03): the catalog's /PageLabels, read raw through qpdf's JSON, and the labels PDFium, which
// Chrome's viewer uses, shows in its page box. Each page draws "Body", and its footer the page's number.
public sealed class PageLabelsDocumentTests
{
    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    // The number printed on each page and the label in the viewer's page box agree (the spec's anti-goal).
    [Fact]
    public void PageLabelsFollowTheNumbering()
    {
        var path = Save(document =>
        {
            Pages(document, 2, page => page.PageNumbers(NumberFormat.LowerRoman));
            Pages(document, 2, page => page.PageNumbers(NumberFormat.Decimal));
            Pages(document, 1, page => page.PageNumbers(NumberFormat.UpperLetters));
            Pages(document, 1, null);
        });

        string[] labels = ["i", "ii", "1", "2", "A", "B"];
        Assert.Equal(labels, Pdfium.PageLabels(path));
        Assert.Equal(labels, Footers(path, 6));
    }

    // The styles the test above doesn't write, each across its edge: IV to V, and z to aa.
    [Fact]
    public void UpperRomanAndLowerLettersAreLabelled()
    {
        var path = Save(document =>
        {
            Pages(document, 2, page => page.PageNumbers(NumberFormat.UpperRoman, 4));
            Pages(document, 2, page => page.PageNumbers(NumberFormat.LowerLetters, 26));
        });

        Assert.Equal([(0, "/R", 4), (2, "/a", 26)], Ranges(path));
        string[] labels = ["IV", "V", "z", "aa"];
        Assert.Equal(labels, Pdfium.PageLabels(path));
        Assert.Equal(labels, Footers(path, 4));
    }

    [Fact]
    public void ARangeHasAStartOnlyWhenItIsntOne()
    {
        var path = Save(document =>
        {
            Pages(document, 2, page => page.PageNumbers(NumberFormat.LowerRoman));
            Pages(document, 1, page => page.PageNumbers(NumberFormat.Decimal, 5));
        });

        Assert.Equal([(0, "/r", null), (2, "/D", 5)], Ranges(path));
    }

    // Review Focus 1.
    [Fact]
    public void AFirstSetWithoutPageNumbersGetsADecimalRange()
    {
        var path = Save(document =>
        {
            Pages(document, 2, null);
            Pages(document, 2, page => page.PageNumbers(NumberFormat.LowerRoman));
        });

        Assert.Equal([(0, "/D", null), (2, "/r", null)], Ranges(path));
        Assert.Equal(["1", "2", "i", "ii"], Pdfium.PageLabels(path));
    }

    // Review Focus 2.
    [Fact]
    public void ARestartInTheSameFormatIsANewRange()
    {
        var path = Save(document =>
        {
            Pages(document, 2, page => page.PageNumbers(NumberFormat.Decimal));
            Pages(document, 2, page => page.PageNumbers(NumberFormat.Decimal));
        });

        Assert.Equal([(0, "/D", null), (2, "/D", null)], Ranges(path));
    }

    [Fact]
    public void ADocumentWithoutPageNumbersHasNoPageLabels()
    {
        var path = Save(document =>
        {
            Pages(document, 2, null);
            Pages(document, 1, null);
        });

        Assert.False(PdfNavigation.Catalog(path).TryGetProperty("/PageLabels", out _));
    }

    // The catalog's /PageLabels number tree: each range's first page, from 0, its style, and its /St if it has one.
    private static List<(int Page, string Style, int? Start)> Ranges(string path)
    {
        var nums = PdfNavigation.Catalog(path).GetProperty("/PageLabels").GetProperty("/Nums").EnumerateArray().ToList();
        return [.. Enumerable.Range(0, nums.Count / 2).Select(i =>
        {
            var range = nums[(2 * i) + 1];
            int? start = range.TryGetProperty("/St", out var value) ? value.GetInt32() : null;
            return (nums[2 * i].GetInt32(), range.GetProperty("/S").GetString()!, start);
        })];
    }

    // A page set of `count` pages, each drawing "Body", with the page's number in the footer.
    private static void Pages(DocumentBuilder document, int count, Action<PageBuilder>? numbering) => document.Page(page =>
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
        page.Footer().Text(text => text.PageNumber());
    });

    // Each page's footer: its words other than "Body", joined by spaces.
    private static List<string> Footers(string path, int pages) =>
        [.. Enumerable.Range(1, pages).Select(n => string.Join(' ', Poppler.Words(path, n).Select(word => word.Text).Where(text => text != "Body")))];

    private static string Save(Action<DocumentBuilder> pages, [System.Runtime.CompilerServices.CallerMemberName] string name = "") =>
        GeneratedFiles.Save(Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Deterministic());
            pages(document);
        }).ToBytes(), name: name);
}
