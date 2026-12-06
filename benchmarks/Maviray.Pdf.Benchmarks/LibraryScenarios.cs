using System.Globalization;

namespace Maviray.Pdf.Benchmarks;

/// <summary>
/// The benchmark scenarios, built with the library (P3 kerning, ligatures and benchmarks spec, BM-01; P3.1 plan, ruling 7):
/// A4 pages with margins of 20 mm, Noto Sans at 10 pt, deterministic. Each call builds its document again.
/// </summary>
public static class LibraryScenarios
{
    /// <summary>
    /// The report's paragraphs: 660 to 667 make exactly 100 pages on 0.6.0's engine, and this is the middle of that range
    /// (P3.1 plan, Task 1, step 2). It stays fixed, so later runs measure the same text.
    /// </summary>
    public const int ReportParagraphs = 664;

    /// <summary>The table's rows.</summary>
    public const int TableRows = 5000;

    /// <summary>The catalogue's pages, of four images each.</summary>
    public const int CataloguePages = 50;

    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    /// <summary>The scenario's document, built and written.</summary>
    public static byte[] Run(Scenario scenario) => scenario switch
    {
        Scenario.Invoice => Invoice(),
        Scenario.Report => Report(),
        Scenario.Table => Table(),
        Scenario.Catalogue => Catalogue(),
        _ => throw new ArgumentOutOfRangeException(nameof(scenario), scenario, "Not a scenario."),
    };

    /// <summary>A one-page invoice: a header, two addresses, 12 items in a table, three totals and a footer.</summary>
    public static byte[] Invoice() => Create(page =>
    {
        page.Header().PaddingBottom(12).Text("Rechnung RE-2026-0042").FontSize(16).Bold();
        page.Content().Column(column =>
        {
            column.Spacing(8);
            column.Item().Row(row =>
            {
                row.Flex().Text("Maviray GmbH\nMusterstraße 1\n50667 Köln");
                row.Flex().Text("Yıldız Lojistik GmbH\nKönigsallee 12\n40212 Düsseldorf");
            });
            column.Item().PaddingTop(12).Table(table =>
            {
                table.Columns(columns => columns.Fixed(30).Flex().Fixed(45).Fixed(70).Fixed(70));
                table.Header(header =>
                {
                    header.Cell().BorderBottom(1, Color.Black).Text("Pos.").Bold();
                    header.Cell().BorderBottom(1, Color.Black).Text("Beschreibung").Bold();
                    header.Cell().BorderBottom(1, Color.Black).AlignRight().Text("Menge").Bold();
                    header.Cell().BorderBottom(1, Color.Black).AlignRight().Text("Einzelpreis").Bold();
                    header.Cell().BorderBottom(1, Color.Black).AlignRight().Text("Betrag").Bold();
                });
                for (var item = 1; item <= 12; item++)
                {
                    table.Cell().PaddingTop(4).Text(item.ToString(CultureInfo.InvariantCulture));
                    table.Cell().PaddingTop(4).Text(string.Create(CultureInfo.InvariantCulture, $"Wartung und Pflege, Los {item:000}"));
                    table.Cell().PaddingTop(4).AlignRight().Text("4");
                    table.Cell().PaddingTop(4).AlignRight().Text("380,00 €");
                    table.Cell().PaddingTop(4).AlignRight().Text("1.520,00 €");
                }
            });
            column.Item().BorderTop(1, Color.Black).AlignRight().Text("Nettobetrag 18.240,00 €");
            column.Item().AlignRight().Text("Umsatzsteuer 19 % 3.465,60 €");
            column.Item().AlignRight().Text("Gesamtbetrag 21.705,60 €").Bold();
        });
        PageFooter(page);
    });

    /// <summary>
    /// A 100-page report: justified paragraphs of German prose, each tallying its words, under a header, over a footer
    /// with the page's number and count and the running total of words.
    /// </summary>
    public static byte[] Report() => Create(page =>
    {
        page.Header().PaddingBottom(8).Text("Jahresbericht 2026").Bold();
        page.Content().Column(column =>
        {
            column.Spacing(6);
            for (var n = 0; n < ReportParagraphs; n++)
            {
                var paragraph = ScenarioText.Paragraph(n);
                column.Item().Tally("words", ScenarioText.Words(paragraph)).Text(text => text.Justify().Span(paragraph));
            }
        });
        page.Footer().PaddingTop(8).Component(new WordCountFooter());
    });

    /// <summary>A table of 5,000 rows across pages, with five columns, its header repeated on every page.</summary>
    public static byte[] Table() => Create(page =>
    {
        page.Content().Table(table =>
        {
            table.Columns(columns => columns.Fixed(45).Flex().Fixed(50).Fixed(70).Fixed(80));
            table.Header(header =>
            {
                header.Cell().BorderBottom(1, Color.Black).Text("Nr.").Bold();
                header.Cell().BorderBottom(1, Color.Black).Text("Artikel").Bold();
                header.Cell().BorderBottom(1, Color.Black).AlignRight().Text("Menge").Bold();
                header.Cell().BorderBottom(1, Color.Black).AlignRight().Text("Preis").Bold();
                header.Cell().BorderBottom(1, Color.Black).AlignRight().Text("Summe").Bold();
            });
            for (var n = 1; n <= TableRows; n++)
            {
                var quantity = (n % 50) + 1;
                var price = 1.25m + (n % 97);
                table.Cell().Text(n.ToString(CultureInfo.InvariantCulture));
                table.Cell().Text(string.Create(CultureInfo.InvariantCulture, $"Kabelbinder, Sorte {n % 37:00}"));
                table.Cell().AlignRight().Text(quantity.ToString(CultureInfo.InvariantCulture));
                table.Cell().AlignRight().Text(string.Create(CultureInfo.InvariantCulture, $"{price:0.00} €"));
                table.Cell().AlignRight().Text(string.Create(CultureInfo.InvariantCulture, $"{price * quantity:0.00} €"));
            }
        });
        PageFooter(page);
    });

    /// <summary>
    /// A catalogue of 50 pages, each with four images in a 2 × 2 grid and a caption under each. The 20 images come in turn,
    /// so each is placed 10 times.
    /// </summary>
    public static byte[] Catalogue() => Create(page =>
    {
        var images = ScenarioImages.All;
        page.Content().Column(column =>
        {
            for (var p = 0; p < CataloguePages; p++)
            {
                if (p > 0)
                {
                    column.Item().PageBreak();
                }

                for (var line = 0; line < 2; line++)
                {
                    var first = (p * 4) + (line * 2);
                    column.Item().PaddingBottom(12).Row(row =>
                    {
                        row.Spacing(12);
                        for (var k = first; k < first + 2; k++)
                        {
                            var image = images[k % images.Count];
                            var caption = string.Create(CultureInfo.InvariantCulture, $"Artikel {k + 1:000}");
                            row.Flex().Column(cell =>
                            {
                                cell.Item().Image(image);
                                cell.Item().Text(caption);
                            });
                        }
                    });
                }
            }
        });
        PageFooter(page);
    });

    private static byte[] Create(Action<PageBuilder> compose) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Deterministic());
        document.Page(page =>
        {
            page.Size(PageSize.A4);
            page.Margin(20, Unit.Millimetre);
            page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10));
            compose(page);
        });
    }).ToBytes();

    private static void PageFooter(PageBuilder page) => page.Footer().AlignCenter().Text(text =>
    {
        text.Span("Seite ");
        text.PageNumber();
        text.Span(" von ");
        text.PageCount();
    });
}
