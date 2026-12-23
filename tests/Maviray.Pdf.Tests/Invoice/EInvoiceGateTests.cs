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

    // A subtotal row, Zwischensumme or Übertrag, as pdftotext's physical layout writes it (CO-11).
    private static readonly Regex SubtotalLine = new(@"^ *(Zwischensumme|Übertrag) +([\d.]+,\d\d) *€ *\r?$", RegexOptions.CultureInvariant | RegexOptions.Multiline);

    // The codes of the units, written here again, so the test doesn't take them from the code that writes the XML.
    private static readonly Dictionary<string, string> UnitCodes = new(StringComparer.Ordinal)
    {
        ["Std."] = "HUR", ["Stk."] = "H87", ["Heft"] = "H87", ["Tag"] = "DAY", ["Seite"] = "ZP", ["km"] = "KMT",
    };

    [Fact]
    public void EInvoiceGateWithObjectStreamsPassesEveryCheck()
    {
        var plainPath = GeneratedFiles.SaveAs(InvoiceDocument.Create(InvoiceSample.Create(), new FontRegistry().RegisterNotoSans(), InvoiceCii.Write(InvoiceSample.Create())).ToBytes(), "-without.pdf");
        var packed = InvoiceDocument.Create(InvoiceSample.Create(), new FontRegistry().RegisterNotoSans(), InvoiceCii.Write(InvoiceSample.Create()), objectStreams: true).ToBytes();

        var path = ObjectStreamsCheck.Check(plainPath, packed, [Renderer.Poppler, Renderer.Pdfium], "3b");
        Mustang.Check(path, InvoiceCii.Write(InvoiceSample.Create()));
        Assert.Equal(packed, InvoiceDocument.Create(InvoiceSample.Create(), new FontRegistry().RegisterNotoSans(), InvoiceCii.Write(InvoiceSample.Create()), objectStreams: true).ToBytes());
    }

    [Fact]
    public void EInvoiceGatePassesEveryCheck()
    {
        var invoice = InvoiceSample.Create();
        var xml = InvoiceCii.Write(invoice);
        var seen = new List<Diagnostic>();
        var bytes = InvoiceDocument.Create(invoice, new FontRegistry().RegisterNotoSans(), xml, seen.Add).ToBytes();
        var path = GeneratedFiles.Save(bytes);
        GeneratedFiles.SaveAs(Encoding.UTF8.GetBytes(string.Join('\n', InvoiceChecks.PageOneStrings(invoice)) + "\n"), ".txt");
        GeneratedFiles.SaveAs(xml, ".xml");

        // 1. Everything the plain invoice's gate checks.
        var pages = InvoiceChecks.Check(path, invoice);
        Assert.Empty(seen);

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
        CheckHeader(root, pages[0], invoice.Bank);
        CheckItems(root, pages);
        CheckSubtotals(root, pages);
        CheckTotals(root, pages[^1], invoice.Bank);
        Assert.All(pages.Skip(1).SkipLast(1), page => Assert.Empty(OtherLines(page, invoice.Bank)));

        // 5. It is the plain invoice but for what an e-invoice adds.
        var plain = InvoiceDocument.Create(invoice, new FontRegistry().RegisterNotoSans()).ToBytes();
        var plainPath = GeneratedFiles.Save(plain, name: "PlainInvoice");
        Assert.Empty(EmbeddedFile.ReadAll(plainPath));
        EInvoiceComparison.CheckPages(plainPath, path);
        EInvoiceComparison.CheckFile(plain, bytes);

        // 6. Deterministic: fresh data and a fresh registry give the same bytes.
        Assert.Equal(
            bytes,
            InvoiceDocument.Create(InvoiceSample.Create(), new FontRegistry().RegisterNotoSans(), InvoiceCii.Write(InvoiceSample.Create())).ToBytes());

        // 7. The logo against Pillow's reading (IM-11), after everything that needs no Python.
        InvoiceChecks.CheckLogoAgainstPillow(path);

        // 8. The validators, last, so a machine without Java runs everything above.
        VeraPdf.Check(path, "3b");
        Mustang.Check(path, xml);

        // 9. Its renders against the approved ones (VR-01).
        Renders.Check(path, "e-invoice", Renderer.Poppler, Renderer.Pdfium);
    }

    private static void CheckHeader(XElement root, string page, string footer)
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
            $"z. Hd. {Text(buyer, "PersonName")}",
            $"USt-IdNr. {Text(seller, "ID")} ",
        ];

        Assert.All(printed, value => Assert.Contains(value, page, StringComparison.Ordinal));
        Assert.Contains($"·IBAN{Text(root, "IBANID")}·", Packed(page), StringComparison.Ordinal);

        // Nothing but the addresses stands between the header and the items. The seller's telephone number isn't in the
        // XML.
        Assert.Equal(
            [
                "AbsenderRechnungsempfänger",
                Packed(seller.Element(Ram + "Name")!.Value + buyer.Element(Ram + "Name")!.Value),
                Packed(Text(seller, "LineOne") + Text(buyer, "LineOne")),
                Text(seller, "PostcodeCode") + Text(seller, "CityName") + Text(buyer, "PostcodeCode") + Text(buyer, "CityName"),
                Packed("Tel. 0221 4711-0z. Hd. " + Text(buyer, "PersonName")),
            ],
            OtherLines(page, footer));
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
            Quantity: Text(line, "BilledQuantity").Replace('.', ','),
            Unit: (string)line.Descendants(Ram + "BilledQuantity").Single().Attribute("unitCode")!,
            Price: Money(line, "ChargeAmount"),
            Rate: Text(line, "RateApplicablePercent"),
            Amount: Money(line, "LineTotalAmount"))).ToList();

        Assert.Equal(385, lines.Count);
        Assert.Equal(lines, printed);
    }

    // The subtotal rows print the sums of the XML's line totals over the positions printed so far: every page but the first
    // starts with the pages before, and every page but the last ends with the pages through it (CO-11).
    private static void CheckSubtotals(XElement root, IReadOnlyList<string> pages)
    {
        var amounts = root.Descendants(Ram + "IncludedSupplyChainTradeLineItem")
            .ToDictionary(line => Text(line, "LineID"), line => Number(line, "LineTotalAmount"), StringComparer.Ordinal);
        var sums = new List<decimal>();
        var sum = 0m;
        foreach (var page in pages)
        {
            sum += ItemLine.Matches(page).Sum(match => amounts[match.Groups[1].Value]);
            sums.Add(sum);
        }

        for (var n = 1; n <= pages.Count; n++)
        {
            List<(string Label, string Amount)> expected = [];
            if (n > 1)
            {
                expected.Add(("Übertrag", InvoiceAmounts.Format(sums[n - 2])));
            }

            if (n < pages.Count)
            {
                expected.Add(("Zwischensumme", InvoiceAmounts.Format(sums[n - 1])));
            }

            Assert.Equal(expected, SubtotalLine.Matches(pages[n - 1]).Select(match => (match.Groups[1].Value, match.Groups[2].Value + " €")));
        }
    }

    // The totals are printed, in their order, and no other line is beside them.
    private static void CheckTotals(XElement root, string page, string footer)
    {
        var settlement = root.Descendants(Ram + "ApplicableHeaderTradeSettlement").Single();
        var taxes = settlement.Elements(Ram + "ApplicableTradeTax").ToList();
        var sums = settlement.Element(Ram + "SpecifiedTradeSettlementHeaderMonetarySummation")!;
        (string Label, string Amount)[] totals =
        [
            ("Nettobetrag", Money(sums, "TaxBasisTotalAmount")),
            .. taxes.Select(tax => ($"Umsatzsteuer {Text(tax, "RateApplicablePercent")} %", Money(tax, "CalculatedAmount"))),
            ("Gesamtbetrag", Money(sums, "GrandTotalAmount")),
        ];

        Assert.Equal(
            [("Nettobetrag", "122.279,80 €"), ("Umsatzsteuer 19 %", "22.291,39 €"), ("Umsatzsteuer 7 %", "346,97 €"), ("Gesamtbetrag", "144.918,16 €")],
            totals);
        Assert.Equal(totals.Select(total => Packed(total.Label + total.Amount)), OtherLines(page, footer));
        Assert.Equal(Number(sums, "GrandTotalAmount"), Number(sums, "DuePayableAmount"));
        Assert.Equal(Number(sums, "GrandTotalAmount"), Number(sums, "TaxBasisTotalAmount") + Number(sums, "TaxTotalAmount"));
    }

    // What stands between the header's date and the footer and is neither the items' headings, nor an item, nor a subtotal
    // row, without its spaces, which the layout mode may drop. The headings are the table's header row, below the
    // addresses on page 1 (TB-10). CheckSubtotals checks the subtotal rows.
    private static IEnumerable<string> OtherLines(string page, string footer)
    {
        var lines = page.Split('\n').Select(line => line.Trim()).ToList();
        var first = lines.FindIndex(line => line.StartsWith("Rechnungsdatum:", StringComparison.Ordinal)) + 1;
        var last = lines.FindIndex(line => line.StartsWith(footer, StringComparison.Ordinal));
        Assert.True(first > 0 && last > first, "The page has no date or no footer.");
        return lines[first..last]
            .Where(line => line.Length > 0 && !line.StartsWith("Pos.", StringComparison.Ordinal) && !ItemLine.IsMatch(line) && !SubtotalLine.IsMatch(line))
            .Select(Packed);
    }

    private static string Packed(string line) => line.Replace(" ", "", StringComparison.Ordinal);

    // An amount as it is printed. One with more decimals would be printed rounded, and wouldn't be the same.
    private static string Money(XElement element, string name)
    {
        var amount = Number(element, name);
        Assert.Equal(Math.Round(amount, 2), amount);
        return InvoiceAmounts.Format(amount);
    }

    private static decimal Number(XElement element, string name) => decimal.Parse(Text(element, name), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);

    // The text of the only element of that name in it.
    private static string Text(XElement element, string name) => element.Descendants(Ram + name).Single().Value;
}
