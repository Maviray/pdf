using System.Globalization;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Skill;

// The samples of the skill's main page: the font registration, and a whole invoice.
public sealed class SetUpSamplesTests
{
    [Fact]
    public void TheInvoiceTakesTwoPages()
    {
        // skill begin: registration
        FontRegistry.Default.RegisterNotoSans();
        // skill end: registration

        var lines = Enumerable.Range(1, 40).Select(number => new InvoiceLine($"Item {number}", number, 9.5m));
        var path = GeneratedFiles.Save(CreateInvoice(new Invoice("2026-0042", "Example Ltd, 1 High Street, London", [.. lines])));

        Qpdf.Check(path);
        var pages = Poppler.ExtractText(path, physicalLayout: true).Split('\f', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, pages.Length);
        Assert.All(pages, page => Assert.Contains("Invoice 2026-0042", page, StringComparison.Ordinal));
        Assert.All(pages, page => Assert.Contains("Quantity", page, StringComparison.Ordinal));
        Assert.Contains("Page 2 of 2", pages[1], StringComparison.Ordinal);
        Assert.DoesNotContain("7,790.00", pages[0], StringComparison.Ordinal);
        Assert.Contains("7,790.00", pages[1], StringComparison.Ordinal);
        Assert.Contains("9,348.00", pages[1], StringComparison.Ordinal);
    }

    // skill begin: invoice
    sealed record InvoiceLine(string Item, decimal Quantity, decimal UnitPrice);

    sealed record Invoice(string Number, string Customer, IReadOnlyList<InvoiceLine> Lines);

    static byte[] CreateInvoice(Invoice invoice)
    {
        var culture = CultureInfo.GetCultureInfo("en-GB");
        var net = invoice.Lines.Sum(line => line.Quantity * line.UnitPrice);
        var vat = Math.Round(net * 0.20m, 2, MidpointRounding.AwayFromZero);

        return Document.Create(document =>
        {
            document.Metadata(metadata => metadata.Title($"Invoice {invoice.Number}").Language("en-GB"));
            document.Page(page =>
            {
                page.Size(PageSize.A4);
                page.Margin(20, Unit.Millimetre);
                page.DefaultTextStyle(style => style.FontSize(10));

                page.Header().PaddingBottom(12).Text($"Invoice {invoice.Number}").FontSize(18).Bold();

                page.Content().Column(column =>
                {
                    column.Spacing(12);
                    column.Item().Text(invoice.Customer);
                    column.Item().Table(table =>
                    {
                        table.Columns(columns => columns.Flex().Fixed(70).Fixed(90));
                        table.Header(header =>
                        {
                            header.Cell().BorderBottom(1, Color.Black).Text("Item").Bold();
                            header.Cell().BorderBottom(1, Color.Black).AlignRight().Text("Quantity").Bold();
                            header.Cell().BorderBottom(1, Color.Black).AlignRight().Text("Amount").Bold();
                        });
                        foreach (var line in invoice.Lines)
                        {
                            table.Cell().PaddingVertical(3).Text(line.Item);
                            table.Cell().PaddingVertical(3).AlignRight().Text(line.Quantity.ToString(culture));
                            table.Cell().PaddingVertical(3).AlignRight().Text(Money(line.Quantity * line.UnitPrice));
                        }
                    });
                    column.Item().KeepTogether().AlignRight().Width(200).Column(totals =>
                    {
                        AddTotal(totals, "Net", net);
                        AddTotal(totals, "VAT 20 %", vat);
                        AddTotal(totals, "Total GBP", net + vat);
                    });
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span("Page ");
                    text.PageNumber();
                    text.Span(" of ");
                    text.PageCount();
                });
            });
        }).ToBytes();

        string Money(decimal amount) => amount.ToString("N2", culture);

        void AddTotal(ColumnBuilder totals, string label, decimal amount) => totals.Item().Row(row =>
        {
            row.Flex().Text(label);
            row.Auto().Text(Money(amount));
        });
    }
    // skill end: invoice
}
