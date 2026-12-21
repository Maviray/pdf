using System.Globalization;

namespace Maviray.Pdf.Tests.Invoice;

/// <summary>
/// The driving invoice (L-17), built only through the public API: a header with the seller, the number and the date on
/// every page, and the logo at its right (IM-11); the two addresses side by side; the items as a table, whose header row
/// holds the column headings on every page; the totals, kept together; and a footer with the bank details, the
/// registration and "Seite X von Y" (TB-10). Every item's amount is tallied: the table ends every page but the last with
/// its Zwischensumme, and starts every page but the first, below the headings, with its Übertrag (CO-11).
/// </summary>
internal static class InvoiceDocument
{
    /// <summary>The page margin on every side, in centimetres.</summary>
    public const double MarginCentimetres = 2;

    /// <summary>The key the items' amounts are tallied under.</summary>
    public const string SubtotalKey = "net";

    public static IReadOnlyList<string> Headings { get; } = ["Pos.", "Beschreibung", "Menge", "Einheit", "Einzelpreis", "USt.", "Betrag"];

    private static readonly Color Grey = Color.FromHex("#666666");

    // Which of the seven columns are flush right: the quantity, the unit price, the VAT rate and the amount.
    private static readonly bool[] FlushRight = [false, false, true, false, true, true, true];

    /// <summary>
    /// The invoice, as an e-invoice when <paramref name="xml"/> is given. Its pages are the same either way. Diagnostics go
    /// to <paramref name="onDiagnostic"/>, when it is given, and <paramref name="textStyle"/> adds to the page's default
    /// text style, as KL-04's test sets kerning.
    /// </summary>
    public static Document Create(
        InvoiceData invoice,
        FontRegistry fonts,
        byte[]? xml = null,
        Action<Diagnostic>? onDiagnostic = null,
        Func<TextStyle, TextStyle>? textStyle = null,
        bool objectStreams = false) =>
        Document.Create(document =>
    {
        document.Settings(settings =>
        {
            _ = settings.Fonts(fonts).Deterministic().ObjectStreams(objectStreams);
            if (onDiagnostic is not null)
            {
                _ = settings.OnDiagnostic(onDiagnostic);
            }
        });
        document.Metadata(metadata => metadata
            .Title($"Rechnung {invoice.Number}")
            .Author(invoice.Seller.Name)
            .Language("de-DE")
            .CreationDate(new DateTimeOffset(2026, 11, 24, 9, 0, 0, TimeSpan.FromHours(1))));
        if (xml is not null)
        {
            document.EInvoice(xml);
        }

        document.Page(page =>
        {
            page.Size(PageSize.A4);
            page.Margin(MarginCentimetres, Unit.Centimetre);
            page.DefaultTextStyle(style => textStyle is null ? style.FontSize(9) : textStyle(style.FontSize(9)));
            page.Header().Column(header => Header(header, invoice));
            page.Content().Column(content => Content(content, invoice));
            page.Footer().Column(footer => Footer(footer, invoice));
        });
    });

    // The logo's box is no taller than the text beside it, 34.05 pt, so the header keeps its height and every item stays
    // where it is. The logo, 3:1, draws at 96 × 32 pt, flush with the right margin (P2.14 plan, ruling 1).
    private static void Header(ColumnBuilder header, InvoiceData invoice)
    {
        header.Item().Row(top =>
        {
            top.Spacing(12);
            top.Flex().Column(text =>
            {
                text.Item().Row(row =>
                {
                    row.Flex().Text(invoice.Seller.Name).Bold().FontSize(16);
                    row.Auto().AlignRight().Text($"Rechnung {invoice.Number}").Bold().FontSize(12);
                });
                text.Item().AlignRight().Text($"Rechnungsdatum: {invoice.Date}");
            });
            top.Fixed(120).Height(32).AlignRight().Image(InvoiceLogo.Png(), ImageFit.Contain);
        });
    }

    private static void Content(ColumnBuilder content, InvoiceData invoice)
    {
        content.Spacing(3);
        content.Item().PaddingTop(10).Row(row =>
        {
            row.Spacing(20);
            row.Flex().Column(column => Address(column, "Absender", invoice.Seller));
            row.Flex().Column(column => Address(column, "Rechnungsempfänger", invoice.Buyer));
        });

        content.Item().Table(table => Items(table, invoice));
        content.Item().KeepTogether().PaddingTop(6).BorderTop(0.75, Color.Black).PaddingTop(4).Column(totals =>
        {
            totals.Spacing(2);
            Total(totals, "Nettobetrag", invoice.Net, bold: false);
            foreach (var rate in invoice.VatRates)
            {
                Total(totals, $"Umsatzsteuer {rate} %", invoice.Vat(rate), bold: false);
            }

            Total(totals, "Gesamtbetrag", invoice.Gross, bold: true);
        });
    }

    private static void Footer(ColumnBuilder footer, InvoiceData invoice)
    {
        footer.Item().PaddingTop(6).BorderTop(0.5, Grey).PaddingTop(4).Text(invoice.Bank).FontSize(7.5).FontColor(Grey);
        footer.Item().Text(invoice.Registration).FontSize(7.5).FontColor(Grey);
        footer.Item().PaddingTop(4).AlignCenter().Text(text =>
        {
            text.Span("Seite ");
            text.PageNumber();
            text.Span(" von ");
            text.PageCount();
        });
    }

    /// <summary>
    /// The items' table: position, description, quantity, unit, unit price, VAT rate and amount. Only the description
    /// grows. The headings are its header row, over a rule, and the Übertrag its second header row; the Zwischensumme is
    /// its footer row. Each row has 2 pt above it, not the 3 pt of the Column of Rows of P1, so that the invoice keeps its
    /// 10 pages with the subtotal rows (P2.18 plan, ruling 2). The header row is the old heading block less those 3 pt
    /// (P2.9 plan, ruling 1).
    /// </summary>
    private static void Items(TableBuilder table, InvoiceData invoice)
    {
        table.Columns(columns => columns.Fixed(24).Flex().Fixed(38).Fixed(38).Fixed(66).Fixed(38).Fixed(70));
        table.Header(header =>
        {
            for (var column = 0; column < Headings.Count; column++)
            {
                ItemCell(header.Cell().PaddingTop(10).PaddingBottom(3).BorderBottom(0.75, Color.Black).PaddingBottom(3), column, Headings[column], bold: true);
            }

            header.Cell(columnSpan: Headings.Count).ShowWhen(page => !page.IsFirst).Component(new InvoiceSubtotalRow("Übertrag", throughThisPage: false));
        });
        table.Footer(footer => footer.Cell(columnSpan: Headings.Count).ShowWhen(page => !page.IsLast).Component(new InvoiceSubtotalRow("Zwischensumme", throughThisPage: true)));
        foreach (var item in invoice.Items)
        {
            string[] cells =
            [
                item.Position.ToString(CultureInfo.InvariantCulture),
                item.Description,
                InvoiceAmounts.Quantity(item.Quantity),
                item.Unit,
                InvoiceAmounts.Format(item.UnitPrice),
                $"{item.VatRate} %",
                InvoiceAmounts.Format(item.Net),
            ];
            for (var column = 0; column < cells.Length; column++)
            {
                var cell = table.Cell().PaddingTop(2);
                ItemCell(column == cells.Length - 1 ? cell.Tally(SubtotalKey, item.Net) : cell, column, cells[column], bold: false);
            }
        }
    }

    // A table has no spacing, so every cell but the first has the 4 pt on its left that the Row had between its cells
    // (P2.9 plan, ruling 2).
    private static void ItemCell(IContainer cell, int column, string text, bool bold)
    {
        if (column > 0)
        {
            cell = cell.PaddingLeft(4);
        }

        Cell(FlushRight[column] ? cell.AlignRight() : cell, text, bold);
    }

    private static void Cell(IContainer container, string text, bool bold)
    {
        var span = container.Text(text);
        if (bold)
        {
            span.Bold();
        }
    }

    private static void Address(ColumnBuilder column, string label, InvoiceParty party)
    {
        column.Item().Text(label).FontSize(7.5).FontColor(Grey);
        column.Item().Text(party.Name).Bold();
        column.Item().Text(party.Street);
        column.Item().Text(party.City);
        column.Item().Text(party.Contact);
    }

    private static void Total(ColumnBuilder totals, string label, decimal amount, bool bold)
    {
        totals.Item().Row(row =>
        {
            Cell(row.Flex().AlignRight(), label, bold);
            Cell(row.Fixed(90).AlignRight(), InvoiceAmounts.Format(amount), bold);
        });
    }
}
