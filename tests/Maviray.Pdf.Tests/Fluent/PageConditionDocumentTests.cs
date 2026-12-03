using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// ShowWhen in documents (spec CO-05): asked on every page in a header, a footer and a table's header rows, with the
// settled page count and last page (CO-04).
public sealed class PageConditionDocumentTests
{
    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    [Fact]
    public void AHeaderItemShowsOnTheEvenPages()
    {
        var path = GeneratedFiles.Save(Sample(
            page => page.Header().Column(header =>
            {
                header.Item().Text("Kopf");
                header.Item().ShowWhen(info => info.Number % 2 == 0).Text("Gerade Seite");
            }),
            content => content.Column(column =>
            {
                for (var n = 1; n <= 4; n++)
                {
                    if (n > 1)
                    {
                        column.Item().PageBreak();
                    }

                    column.Item().Text($"Inhalt {n}");
                }
            })).ToBytes());

        var pages = Poppler.ExtractText(path).Split('\f')[..4];

        Assert.Equal([false, true, false, true], pages.Select(page => page.Contains("Gerade Seite", StringComparison.Ordinal)));
    }

    [Fact]
    public void ATableHeaderCellShowsOnTheLaterPages()
    {
        var path = GeneratedFiles.Save(Sample(content: content => content.Table(table =>
        {
            table.Columns(columns => columns.Flex());
            table.Header(header => header.Cell().ShowWhen(info => !info.IsFirst).Text("Fortsetzung"));
            for (var row = 1; row <= 150; row++)
            {
                table.Cell().Text($"Zeile {row}");
            }
        })).ToBytes());

        var pages = Poppler.ExtractText(path).Split('\f');

        Assert.Equal("3", Poppler.Info(path)["Pages"]);
        Assert.Equal([false, true, true], pages[..3].Select(page => page.Contains("Fortsetzung", StringComparison.Ordinal)));
    }

    // Without the passes every page would show it, because no page would know it is the last.
    [Fact]
    public void AFooterHiddenOnTheLastPageUsesTheSettledLastPage()
    {
        var path = GeneratedFiles.Save(Sample(
            page => page.Footer().ShowWhen(info => !info.IsLast).Text("Fortsetzung folgt"),
            content => content.Column(column =>
            {
                column.Item().Text("Eins");
                column.Item().PageBreak();
                column.Item().Text("Zwei");
                column.Item().PageBreak();
                column.Item().Text("Drei");
            })).ToBytes());

        var pages = Poppler.ExtractText(path).Split('\f');

        Assert.Equal([true, true, false], pages[..3].Select(page => page.Contains("Fortsetzung folgt", StringComparison.Ordinal)));
    }

    // A Column puts spacing only between items that take height (L-06), so a hidden item opens no gap.
    [Fact]
    public void AHiddenItemOpensNoGap()
    {
        var path = GeneratedFiles.Save(Sample(content: content => content.Column(column =>
        {
            column.Spacing(10);
            column.Item().Text("Erste");
            column.Item().ShowWhen(_ => false).Text("Zweite");
            column.Item().Text("Dritte");
        })).ToBytes());

        var words = Poppler.Words(path, 1);
        var (first, third) = (words.Single(word => word.Text == "Erste"), words.Single(word => word.Text == "Dritte"));

        Assert.DoesNotContain(words, word => word.Text == "Zweite");
        Assert.Equal(first.YMax + 10, third.YMin, 3);
    }

    [Fact]
    public void ANullConditionThrows() =>
        Assert.Throws<ArgumentNullException>(() => Sample(content: content => content.ShowWhen(null!).Text("x")).ToBytes());

    [Fact]
    public void AnExceptionFromTheConditionPropagatesAsItself()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Sample(content: content => content.ShowWhen(_ => throw new InvalidOperationException("Bedingung")).Text("x")).ToBytes());

        Assert.Equal("Bedingung", error.Message);
    }

    private static Document Sample(Action<PageBuilder>? slots = null, Action<IContainer>? content = null) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Deterministic());
        document.Page(page =>
        {
            page.Size(PageSize.A4);
            page.Margin(20, Unit.Millimetre);
            page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10));
            slots?.Invoke(page);
            content?.Invoke(page.Content());
        });
    });
}
