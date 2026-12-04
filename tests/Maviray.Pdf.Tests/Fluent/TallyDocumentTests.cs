using System.Globalization;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Tallies in documents (spec CO-06): a running subtotal carried from page to page, as the driving invoice will have it,
// checked against sums computed from the data, not read back as they were printed.
public sealed class TallyDocumentTests
{
    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    private static readonly Regex RowNumber = new(@"Zeile (\d+)\b", RegexOptions.CultureInvariant);

    [Fact]
    public void ACarriedSubtotalMatchesTheData()
    {
        var path = GeneratedFiles.Save(Sample(
            page =>
            {
                page.Header().Component(new Carried());
                page.Footer().Component(new Subtotal());
            },
            content => content.Table(table =>
            {
                table.Columns(columns =>
                {
                    columns.Flex();
                    columns.Fixed(80);
                });
                for (var row = 1; row <= 150; row++)
                {
                    table.Cell().Text($"Zeile {row}");
                    table.Cell().Tally("net", Amount(row)).AlignRight().Text(Amount(row).ToString("0.00", CultureInfo.InvariantCulture));
                }
            })).ToBytes());

        var pages = Poppler.ExtractText(path).Split('\f')[..3];
        var before = 0m;
        foreach (var page in pages)
        {
            var rows = RowNumber.Matches(page).Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)).ToList();
            var through = before + rows.Sum(Amount);
            Assert.Contains(string.Create(CultureInfo.InvariantCulture, $"Übertrag {before:0.00}"), page, StringComparison.Ordinal);
            Assert.Contains(string.Create(CultureInfo.InvariantCulture, $"Zwischensumme {through:0.00}"), page, StringComparison.Ordinal);
            before = through;
        }

        Assert.Equal(150, pages.Sum(page => RowNumber.Matches(page).Count));
    }

    [Fact]
    public void ATallyInATableFooterRowAddsOnEveryPage()
    {
        var path = GeneratedFiles.Save(Sample(
            page => page.Footer().Component(new Printed("f")),
            content => content.Table(table =>
            {
                table.Columns(columns => columns.Flex());
                for (var row = 1; row <= 150; row++)
                {
                    table.Cell().Text($"Zeile {row}");
                }

                table.Footer(footer => footer.Cell().Tally("f", 1m).Text("Fuß"));
            })).ToBytes());

        var pages = Poppler.ExtractText(path).Split('\f')[..3];

        Assert.All(pages, page => Assert.Contains("f=1", page, StringComparison.Ordinal));
    }

    [Fact]
    public void KeysCompareOrdinally()
    {
        var path = GeneratedFiles.Save(Sample(
            page => page.Footer().Row(row =>
            {
                row.Flex().Component(new Printed("net"));
                row.Flex().Component(new Printed("Net"));
            }),
            content => content.Column(column =>
            {
                column.Item().Tally("net", 1m).Text("klein");
                column.Item().Tally("Net", 10m).Text("groß");
            })).ToBytes());

        var text = Poppler.ExtractText(path);

        Assert.Contains("net=1", text, StringComparison.Ordinal);
        Assert.Contains("Net=10", text, StringComparison.Ordinal);
    }

    [Fact]
    public void AHiddenTallyAddsNothing()
    {
        var path = GeneratedFiles.Save(Sample(
            page => page.Footer().Component(new Printed("n")),
            content => content.Column(column =>
            {
                column.Item().ShowWhen(_ => false).Tally("n", 5m).Text("versteckt");
                column.Item().Tally("n", 2m).Text("sichtbar");
            })).ToBytes());

        Assert.Contains("n=2", Poppler.ExtractText(path), StringComparison.Ordinal);
    }

    // A condition directly inside the tally, as `.Tally(...).ShowWhen(...)` builds it, hides the amount too (spec CO-06;
    // P2.16 review).
    [Fact]
    public void AConditionDirectlyInsideTheTallyHidesItsAmountToo()
    {
        var path = GeneratedFiles.Save(Sample(
            page => page.Footer().Component(new Printed("n")),
            content => content.Column(column =>
            {
                column.Item().Tally("n", 5m).ShowWhen(_ => false).Text("versteckt");
                column.Item().Tally("n", 2m).Text("sichtbar");
            })).ToBytes());

        Assert.Contains("n=2", Poppler.ExtractText(path), StringComparison.Ordinal);
    }

    // A tally of 0 is no tally: passes that differ only by one tell every page the same, so they have settled (P2.16
    // review). Here the third pass ends with z at 0 and the fourth without it.
    [Fact]
    public void AZeroTallyThatComesAndGoesSettles()
    {
        var path = GeneratedFiles.Save(Sample(content: content => content.Column(column =>
        {
            column.Item().ShowWhen(page => page.IsLast).Tally("a", 1m).Text("Posten A");
            column.Item().ShowWhen(page => page.Tally("a") == 1m).Tally("b", 1m).Text("Posten B");
            column.Item().ShowWhen(page => page.Tally("a") == 1m && page.Tally("b") == 0m).Tally("z", 0m).Text("Posten Null");
        })).ToBytes());

        var text = Poppler.ExtractText(path);

        Assert.Contains("Posten B", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Posten Null", text, StringComparison.Ordinal);
    }

    [Fact]
    public void TalliesNothingReadsChangeNoByte()
    {
        var tallied = Sample(content: content => content.Column(column =>
        {
            column.Item().Tally("n", 1m).Text("Eins");
            column.Item().Tally("n", 2m).Text("Zwei");
        })).ToBytes();
        var plain = Sample(content: content => content.Column(column =>
        {
            column.Item().Text("Eins");
            column.Item().Text("Zwei");
        })).ToBytes();

        Assert.Equal(plain, tallied);
    }

    // A tally alone is read by nothing, so its page set runs no layout passes (P2.16 plan, ruling 7).
    [Fact]
    public void ATallyAloneRunsNoPasses()
    {
        var page = new PageBuilder();
        page.Content().Tally("n", 1m).Text("Eins");

        Assert.False(page.Build(Fonts).UsesPageInfo);
    }

    [Fact]
    public void BadKeysThrowAtTheCall()
    {
        Assert.Throws<ArgumentNullException>(() => Sample(content: content => content.Tally(null!, 1m).Text("x")).ToBytes());
        Assert.Throws<ArgumentException>(() => Sample(content: content => content.Tally("  ", 1m).Text("x")).ToBytes());
    }

    private static decimal Amount(int row) => row * 1.25m;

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

    private sealed class Carried : IPageComponent
    {
        public void Compose(IContainer container, PageInfo page) =>
            container.Text(string.Create(CultureInfo.InvariantCulture, $"Übertrag {page.TallyBefore("net"):0.00}"));
    }

    private sealed class Subtotal : IPageComponent
    {
        public void Compose(IContainer container, PageInfo page) =>
            container.Text(string.Create(CultureInfo.InvariantCulture, $"Zwischensumme {page.TallyBefore("net") + page.Tally("net"):0.00}"));
    }

    private sealed class Printed(string key) : IPageComponent
    {
        public void Compose(IContainer container, PageInfo page) =>
            container.Text(string.Create(CultureInfo.InvariantCulture, $"{key}={page.Tally(key)}"));
    }
}
