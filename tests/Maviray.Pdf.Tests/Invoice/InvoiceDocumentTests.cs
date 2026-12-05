using System.Globalization;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Invoice;

// The driving invoice's data and amounts (L-17), before the gate checks the document they make.
public sealed class InvoiceDocumentTests
{
    // 402 items put 37 on page 10. Below them and the page's Zwischensumme the totals' first line fits, but not all four, so
    // they move to page 11 whole (TB-10). Page 10 then isn't the last page, so it keeps its Zwischensumme, and page 11,
    // without the table, has no Übertrag (P2.18 plan, ruling 5).
    [Fact]
    public void TheTotalsMoveToTheNextPageWhole()
    {
        var seen = new List<Diagnostic>();
        var invoice = InvoiceSample.Create(402);
        var bytes = InvoiceDocument.Create(invoice, new FontRegistry().RegisterNotoSans(), onDiagnostic: seen.Add).ToBytes();
        var path = GeneratedFiles.Save(bytes);

        var pages = Poppler.ExtractText(path, physicalLayout: true).Split('\f');

        Assert.Equal("11", Poppler.Info(path)["Pages"]);
        Assert.All(
            ["Nettobetrag", "Umsatzsteuer 19 %", "Umsatzsteuer 7 %", "Gesamtbetrag"],
            label => Assert.Contains(label, pages[10], StringComparison.Ordinal));
        Assert.DoesNotContain(", Los ", pages[10], StringComparison.Ordinal);
        Assert.DoesNotContain("Nettobetrag", pages[9], StringComparison.Ordinal);
        Assert.Equal(37, pages[9].Split(", Los ").Length - 1);
        var subtotal = pages[9].Split('\n').Single(line => line.Contains("Zwischensumme", StringComparison.Ordinal));
        Assert.Equal("Zwischensumme" + InvoiceAmounts.Format(invoice.Net).Replace(" ", "", StringComparison.Ordinal), subtotal.Trim().Replace(" ", "", StringComparison.Ordinal));
        Assert.DoesNotContain("Übertrag", pages[10], StringComparison.Ordinal);
        Assert.Empty(seen);
    }

    // The headings used to stand between the date and the addresses. Now that they are the table's header row, the
    // addresses keep 10 pt above them (P2.9 plan, ruling 5).
    [Fact]
    public void OnPage1TheAddressesStandClearOfTheDate()
    {
        var bytes = InvoiceDocument.Create(InvoiceSample.Create(), new FontRegistry().RegisterNotoSans()).ToBytes();
        var words = Poppler.Words(GeneratedFiles.Save(bytes), page: 1);

        var date = words.Single(word => word.Text == "Rechnungsdatum:");
        var label = words.Single(word => word.Text == "Absender");

        Assert.True(label.YMin - date.YMax >= 10 - 0.001, $"Absender starts {label.YMin - date.YMax:0.###} pt below the date.");
    }

    [Theory]
    [InlineData("1234.5", "1.234,50 €")]
    [InlineData("0", "0,00 €")]
    [InlineData("1234567.891", "1.234.567,89 €")]
    [InlineData("0.005", "0,01 €")]
    public void AmountsAreGerman(string value, string expected) =>
        Assert.Equal(expected, InvoiceAmounts.Format(decimal.Parse(value, CultureInfo.InvariantCulture)));

    [Fact]
    public void TheTotalsAddUp()
    {
        var invoice = InvoiceSample.Create() with
        {
            Items = [new InvoiceItem(1, "A", 2, "Stk.", 100m, 19), new InvoiceItem(2, "B", 3, "Std.", 10.50m, 7)],
        };

        Assert.Equal((231.50m, 38.00m, 2.21m, 271.71m), (invoice.Net, invoice.Vat(19), invoice.Vat(7), invoice.Gross));
    }

    // The e-invoice needs more data than the pages print, and the pages must not change for it (E-10).
    [Fact]
    public void ThePrintedStringsAreAsBefore()
    {
        var invoice = InvoiceSample.Create();

        Assert.Equal(
            ["Maviray GmbH", "Hohenzollernring 72", "50672 Köln", "Tel. 0221 4711-0", "Yıldız Lojistik GmbH", "İnönü-Straße 14", "40210 Düsseldorf", "z. Hd. Ayşe Kılıç"],
            new[] { invoice.Seller, invoice.Buyer }.SelectMany(party => new[] { party.Name, party.Street, party.City, party.Contact }));
        Assert.Equal(("RE-2026-0042", "24.11.2026"), (invoice.Number, invoice.Date));
        Assert.Equal("Sparkasse KölnBonn · IBAN DE89 3704 0044 0532 0130 00 · BIC COLSDE33", invoice.Bank);
        Assert.Equal("Amtsgericht Köln HRB 99999 · USt-IdNr. DE999999999 · Geschäftsführung: Erika Mustermann", invoice.Registration);
    }

    [Fact]
    public void TheBankLineAndTheRegistrationAgreeWithTheXmlsData()
    {
        var invoice = InvoiceSample.Create();

        Assert.Equal(("DE89370400440532013000", "DE999999999"), (invoice.Iban, invoice.SellerVatId));
        Assert.Contains($"·IBAN{invoice.Iban}·", invoice.Bank.Replace(" ", "", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Contains($" USt-IdNr. {invoice.SellerVatId} ", invoice.Registration, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Std.", "HUR")]
    [InlineData("Stk.", "H87")]
    [InlineData("Tag", "DAY")]
    [InlineData("Seite", "ZP")]
    [InlineData("Heft", "H87")]
    [InlineData("km", "KMT")]
    public void EveryUnitHasACode(string unit, string code)
    {
        Assert.Equal(code, new InvoiceItem(1, "A", 1, unit, 1, 19).UnitCode);
        Assert.Contains(InvoiceSample.Create().Items, item => item.Unit == unit);
    }

    [Fact]
    public void AnotherUnitThrows() =>
        Assert.Throws<InvalidOperationException>(() => new InvoiceItem(1, "A", 1, "Pfund", 1, 19).UnitCode);

    [Fact]
    public void TheDescriptionsAreUniqueAndNoneHoldsAnother()
    {
        var descriptions = InvoiceSample.Create().Items.Select(item => item.Description).ToList();

        Assert.All(descriptions, description => Assert.Single(descriptions, other => other.Contains(description, StringComparison.Ordinal)));
    }

    [Fact]
    public void TheTurkishAndCyrillicStringsAreInTheData()
    {
        var invoice = InvoiceSample.Create();
        var text = string.Join("\n", [invoice.Buyer.Name, invoice.Buyer.Street, invoice.Buyer.City, invoice.Buyer.Contact, .. invoice.Items.Select(item => item.Description)]);

        Assert.All(InvoiceSample.TurkishAndCyrillic, value => Assert.Contains(value, text, StringComparison.Ordinal));
        Assert.Contains(InvoiceSample.TurkishAndCyrillic, value => value.Any(c => c is >= 'Ѐ' and <= 'ӿ'));
        Assert.Contains(InvoiceSample.TurkishAndCyrillic, value => value.Any(c => c is 'İ' or 'ı' or 'ş' or 'ğ'));
    }
}
