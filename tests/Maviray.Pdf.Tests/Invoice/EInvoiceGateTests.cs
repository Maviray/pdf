using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Invoice;

/// <summary>
/// The e-invoice gate (E-10): the driving invoice as an EN 16931 e-invoice, with every check. The file is saved as
/// <c>EInvoiceGatePassesEveryCheck.pdf</c>, with the strings page 1 must copy out beside it as <c>.txt</c>, and the XML it
/// carries as <c>.xml</c>. <c>docs/qa/checklists/viewer-check.md</c> describes the file for the check by hand. Keep this
/// test's name, the layout and the checklist in step.
/// </summary>
public sealed class EInvoiceGateTests
{
    private static readonly XNamespace Rsm = "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100";
    private static readonly XNamespace Ram = "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100";
    private static readonly XNamespace Udt = "urn:un:unece:uncefact:data:standard:UnqualifiedDataType:100";

    // An item as pdftotext's physical layout writes it: position, description, quantity and unit, price, rate and amount.
    // That mode may drop a space inside a cell that is in the file, such as the one of "7 %".
    private static readonly Regex ItemLine = new(
        @"^ *(\d+) +(\S.*, Los \d{3}) +([\d,]+) *([^\s\d]+) +([\d.]+,\d\d) *€ +(\d+) *% +([\d.]+,\d\d) *€ *\r?$",
        RegexOptions.CultureInvariant | RegexOptions.Multiline);

    // The codes of the units, written here again, so the test doesn't take them from the code that writes the XML.
    private static readonly Dictionary<string, string> UnitCodes = new(StringComparer.Ordinal)
    {
        ["Std."] = "HUR", ["Stk."] = "H87", ["Heft"] = "H87", ["Tag"] = "DAY", ["Seite"] = "ZP", ["km"] = "KMT",
    };

    [Fact]
    public void EInvoiceGatePassesEveryCheck()
    {
        var invoice = InvoiceSample.Create();
        var xml = InvoiceCii.Write(invoice);
        var bytes = InvoiceDocument.Create(invoice, new FontRegistry().RegisterNotoSans(), xml).ToBytes();
        var path = GeneratedFiles.Save(bytes);
        GeneratedFiles.SaveAs(Encoding.UTF8.GetBytes(string.Join('\n', InvoiceChecks.PageOneStrings(invoice)) + "\n"), ".txt");
        GeneratedFiles.SaveAs(xml, ".xml");

        // 1. Everything the plain invoice's gate checks.
        var pages = InvoiceChecks.Check(path, invoice);

        // 2. One file is attached, the XML, byte for byte.
        var file = Assert.Single(EmbeddedFile.ReadAll(path));
        Assert.Equal("factur-x.xml", file.Name);
        Assert.Equal(xml, file.Content);

        // 3. The metadata names PDF/A-3b, and the profile of that XML.
        var metadata = Poppler.Metadata(path);
        Assert.Contains("<pdfaid:part>3</pdfaid:part><pdfaid:conformance>B</pdfaid:conformance>", metadata, StringComparison.Ordinal);
        Assert.Equal(["EN 16931"], Regex.Matches(metadata, "<fx:ConformanceLevel>(.*?)</fx:ConformanceLevel>").Select(match => match.Groups[1].Value));
        var root = XDocument.Parse(Encoding.UTF8.GetString(file.Content)).Root!;
        Assert.Equal("urn:cen.eu:en16931:2017", Text(root.Element(Rsm + "ExchangedDocumentContext")!, "ID"));

        // 4. That XML says what the pages print.
        CheckHeader(root, pages[0]);
        CheckItems(root, pages);
        CheckTotals(root, pages[^1]);

        // 5. The pages are the plain invoice's, pixel for pixel, and that comparison can fail.
        CheckPages(path, bytes, invoice);

        // 6. Deterministic: fresh data and a fresh registry give the same bytes.
        Assert.Equal(
            bytes,
            InvoiceDocument.Create(InvoiceSample.Create(), new FontRegistry().RegisterNotoSans(), InvoiceCii.Write(InvoiceSample.Create())).ToBytes());

        // 7. The validators, last, so a machine without Java runs everything above.
        VeraPdf.Check(path, "3b");
        Mustang.Check(path, xml);
    }

    private static void CheckHeader(XElement root, string page)
    {
        var document = root.Element(Rsm + "ExchangedDocument")!;
        var date = DateOnly.ParseExact(document.Descendants(Udt + "DateTimeString").Single().Value, "yyyyMMdd", CultureInfo.InvariantCulture);
        var seller = root.Descendants(Ram + "SellerTradeParty").Single();
        var buyer = root.Descendants(Ram + "BuyerTradeParty").Single();
        string[] printed =
        [
            $"Rechnung {Text(document, "ID")}",
            $"Rechnungsdatum: {date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)}",
            .. new[] { seller, buyer }.SelectMany(party => new[]
            {
                party.Element(Ram + "Name")!.Value, Text(party, "LineOne"), $"{Text(party, "PostcodeCode")} {Text(party, "CityName")}",
            }),
            Text(buyer, "PersonName"),
            $"USt-IdNr. {Text(seller, "ID")} ",
        ];

        Assert.All(printed, value => Assert.Contains(value, page, StringComparison.Ordinal));
        Assert.Contains($"·IBAN{Text(root, "IBANID")}·", page.Replace(" ", "", StringComparison.Ordinal), StringComparison.Ordinal);
    }

    // Every line of the XML is printed, in its order, and no other one is.
    private static void CheckItems(XElement root, IReadOnlyList<string> pages)
    {
        var printed = pages.SelectMany(page => ItemLine.Matches(page)).Select(match => (
            Position: match.Groups[1].Value,
            Name: match.Groups[2].Value,
            Quantity: match.Groups[3].Value,
            Unit: UnitCodes[match.Groups[4].Value],
            Price: match.Groups[5].Value + " €",
            Rate: match.Groups[6].Value,
            Amount: match.Groups[7].Value + " €"));
        var lines = root.Descendants(Ram + "IncludedSupplyChainTradeLineItem").Select(line => (
            Position: Text(line, "LineID"),
            Name: Text(line, "Name"),
            Quantity: InvoiceAmounts.Quantity(Number(line, "BilledQuantity")),
            Unit: (string)line.Descendants(Ram + "BilledQuantity").Single().Attribute("unitCode")!,
            Price: InvoiceAmounts.Format(Number(line, "ChargeAmount")),
            Rate: Text(line, "RateApplicablePercent"),
            Amount: InvoiceAmounts.Format(Number(line, "LineTotalAmount")))).ToList();

        Assert.Equal(385, lines.Count);
        Assert.Equal(lines, printed);
    }

    private static void CheckTotals(XElement root, string page)
    {
        var settlement = root.Descendants(Ram + "ApplicableHeaderTradeSettlement").Single();
        var taxes = settlement.Elements(Ram + "ApplicableTradeTax").ToList();
        var sums = settlement.Element(Ram + "SpecifiedTradeSettlementHeaderMonetarySummation")!;
        (string Label, string Amount)[] totals =
        [
            ("Nettobetrag", InvoiceAmounts.Format(Number(sums, "TaxBasisTotalAmount"))),
            .. taxes.Select(tax => ($"Umsatzsteuer {Text(tax, "RateApplicablePercent")} %", InvoiceAmounts.Format(Number(tax, "CalculatedAmount")))),
            ("Gesamtbetrag", InvoiceAmounts.Format(Number(sums, "GrandTotalAmount"))),
        ];

        Assert.Equal(
            [("Nettobetrag", "122.279,80 €"), ("Umsatzsteuer 19 %", "22.291,39 €"), ("Umsatzsteuer 7 %", "346,97 €"), ("Gesamtbetrag", "144.918,16 €")],
            totals);
        Assert.All(totals, total => Assert.Matches($@"(?m)^ *{Regex.Escape(total.Label)} +{Regex.Escape(total.Amount)} *\r?$", page));
        Assert.Equal(Number(sums, "GrandTotalAmount"), Number(sums, "DuePayableAmount"));
        Assert.Equal(Number(sums, "GrandTotalAmount"), Number(sums, "TaxBasisTotalAmount") + Number(sums, "TaxTotalAmount"));
    }

    private static void CheckPages(string path, byte[] bytes, InvoiceData invoice)
    {
        var plain = InvoiceDocument.Create(invoice, new FontRegistry().RegisterNotoSans()).ToBytes();
        var plainPath = GeneratedFiles.Save(plain, name: "PlainInvoice");

        // The plain one is another file, without the XML.
        Assert.NotEqual(path, plainPath);
        Assert.NotEqual(bytes, plain);
        Assert.Empty(EmbeddedFile.ReadAll(plainPath));

        var (expected, actual) = (Poppler.Render(plainPath), Poppler.Render(path));
        Assert.Equal((10, 10), (expected.Count, actual.Count));
        for (var n = 0; n < 10; n++)
        {
            Assert.True(actual[n].IsSameAs(expected[n]), $"Page {n + 1} isn't the plain invoice's.");
            Assert.False(actual[n].IsSameAs(expected[(n + 1) % 10]), $"Page {n + 1} can't be told from the next one.");
        }
    }

    private static decimal Number(XElement element, string name) => decimal.Parse(Text(element, name), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);

    // The text of the only element of that name in it.
    private static string Text(XElement element, string name) => element.Descendants(Ram + name).Single().Value;
}
