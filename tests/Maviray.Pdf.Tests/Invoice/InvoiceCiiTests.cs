using System.Globalization;
using System.Text;
using System.Xml.Linq;

namespace Maviray.Pdf.Tests.Invoice;

// The XML of the driving invoice (E-10), read back without the code that writes it. Mustang checks it in the gate.
public sealed class InvoiceCiiTests
{
    private static readonly XNamespace Rsm = "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100";
    private static readonly XNamespace Ram = "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100";
    private static readonly XNamespace Udt = "urn:un:unece:uncefact:data:standard:UnqualifiedDataType:100";

    [Fact]
    public void TheFormIsUtf8()
    {
        var xml = InvoiceCii.Write(InvoiceSample.Create());

        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"utf-8\"?><rsm:CrossIndustryInvoice ", Encoding.UTF8.GetString(xml), StringComparison.Ordinal);
        Assert.True(xml.AsSpan().IndexOf("İnönü-Straße 14"u8) > 0);
        Assert.True(xml.AsSpan().IndexOf("Übersetzung Наталья Ковалёва, Los 004"u8) > 0);
    }

    [Fact]
    public void TheHeaderIsTheInvoices()
    {
        var root = Read(InvoiceSample.Create());

        Assert.Equal("urn:cen.eu:en16931:2017", Single(root, "ExchangedDocumentContext", "GuidelineSpecifiedDocumentContextParameter", "ID"));
        Assert.Equal("RE-2026-0042", Single(root, "ExchangedDocument", "ID"));
        Assert.Equal("380", Single(root, "ExchangedDocument", "TypeCode"));
        Assert.Equal("EUR", Single(root, "SupplyChainTradeTransaction", "ApplicableHeaderTradeSettlement", "InvoiceCurrencyCode"));
        Assert.Equal(["20261124", "20261124"], root.Descendants(Udt + "DateTimeString").Select(date => date.Value));
        Assert.All(root.Descendants(Udt + "DateTimeString"), date => Assert.Equal("102", (string?)date.Attribute("format")));
    }

    [Fact]
    public void ThePartiesAreTheInvoices()
    {
        var root = Read(InvoiceSample.Create());
        string[] agreement = ["SupplyChainTradeTransaction", "ApplicableHeaderTradeAgreement"];
        string[] Party(string party) =>
        [
            Single(root, [.. agreement, party, "Name"]),
            Single(root, [.. agreement, party, "PostalTradeAddress", "LineOne"]),
            Single(root, [.. agreement, party, "PostalTradeAddress", "PostcodeCode"]),
            Single(root, [.. agreement, party, "PostalTradeAddress", "CityName"]),
            Single(root, [.. agreement, party, "PostalTradeAddress", "CountryID"]),
        ];

        Assert.Equal(["Maviray GmbH", "Hohenzollernring 72", "50672", "Köln", "DE"], Party("SellerTradeParty"));
        Assert.Equal(["Yıldız Lojistik GmbH", "İnönü-Straße 14", "40210", "Düsseldorf", "DE"], Party("BuyerTradeParty"));
        Assert.Equal("Ayşe Kılıç", Single(root, [.. agreement, "BuyerTradeParty", "DefinedTradeContact", "PersonName"]));
        Assert.Equal("DE999999999", Single(root, [.. agreement, "SellerTradeParty", "SpecifiedTaxRegistration", "ID"]));
        Assert.Equal("VA", (string?)Assert.Single(root.Descendants(Ram + "SpecifiedTaxRegistration")).Element(Ram + "ID")!.Attribute("schemeID"));
        Assert.Equal("DE89370400440532013000", Assert.Single(root.Descendants(Ram + "IBANID")).Value);
        Assert.Equal("58", Single(root, "SupplyChainTradeTransaction", "ApplicableHeaderTradeSettlement", "SpecifiedTradeSettlementPaymentMeans", "TypeCode"));
        Assert.Equal(
            "Zahlbar innerhalb von 14 Tagen ohne Abzug.",
            Single(root, "SupplyChainTradeTransaction", "ApplicableHeaderTradeSettlement", "SpecifiedTradePaymentTerms", "Description"));
    }

    [Fact]
    public void TheTotalsAreThePrintedOnes()
    {
        var root = Read(InvoiceSample.Create());

        Assert.Equal(
            ["122279.80", "122279.80", "22638.36", "144918.16", "144918.16"],
            Assert.Single(root.Descendants(Ram + "SpecifiedTradeSettlementHeaderMonetarySummation")).Elements().Select(total => total.Value));
        Assert.Equal([("19", "117323.10", "22291.39"), ("7", "4956.70", "346.97")], Taxes(root));
    }

    [Fact]
    public void EveryItemIsALine()
    {
        var invoice = InvoiceSample.Create();

        var lines = Lines(Read(invoice));

        Assert.Equal(385, lines.Count);
        Assert.Equal(("1", "Wartung Serverraum Köln, Los 001", "2", "HUR", "95.00", "19", "190.00"), lines[0]);
        Assert.Equal(("8", "Fahrtkosten nach Iğdır, Los 008", "48", "KMT", "0.30", "19", "14.40"), lines[7]);
        Assert.Equal(("385", "Lizenz Backup-Software, Los 385", "2", "H87", "12.00", "19", "24.00"), lines[384]);
        Assert.Equal(invoice.Items.Select(item => item.Description), lines.Select(line => line.Name));
        Assert.Equal(Enumerable.Range(1, 385).Select(n => n.ToString(CultureInfo.InvariantCulture)), lines.Select(line => line.Number));
        Assert.Equal(122279.80m, lines.Sum(line => decimal.Parse(line.Amount, CultureInfo.InvariantCulture)));
    }

    // Half a cent, a price with three decimals, a quantity with one, a whole amount, and VAT on the sum of a rate: on each
    // line alone it would be 3 × 0.04.
    [Fact]
    public void AmountsAreRounded()
    {
        var invoice = InvoiceSample.Create() with
        {
            Items =
            [
                new InvoiceItem(1, "A", 2.5m, "Std.", 0.30m, 19),
                new InvoiceItem(2, "B", 3, "Stk.", 0.335m, 19),
                new InvoiceItem(3, "C", 1.0m, "Tag", 100m, 19),
                new InvoiceItem(4, "D", 1, "Stk.", 0.50m, 7),
                new InvoiceItem(5, "E", 1, "Stk.", 0.50m, 7),
                new InvoiceItem(6, "F", 1, "Stk.", 0.5m, 7),
            ],
        };

        var root = Read(invoice);

        Assert.Equal(
            [("2.5", "0.30", "0.75"), ("3", "0.335", "1.01"), ("1", "100.00", "100.00"), ("1", "0.50", "0.50"), ("1", "0.50", "0.50"), ("1", "0.50", "0.50")],
            Lines(root).Select(line => (line.Quantity, line.Price, line.Amount)));
        Assert.Equal([("19", "101.76", "19.33"), ("7", "1.50", "0.11")], Taxes(root));
        Assert.Equal(
            ["103.26", "103.26", "19.44", "122.70", "122.70"],
            Assert.Single(root.Descendants(Ram + "SpecifiedTradeSettlementHeaderMonetarySummation")).Elements().Select(total => total.Value));
    }

    [Fact]
    public void NamesAreEscaped()
    {
        var sample = InvoiceSample.Create();
        const string Name = "A & B <C> \"D\" ]]> 'E'";

        var root = Read(sample with { Items = [new InvoiceItem(1, Name, 1, "Stk.", 1, 19)], Buyer = sample.Buyer with { Name = Name } });

        Assert.Equal(Name, Assert.Single(Lines(root)).Name);
        Assert.Equal(Name, Single(root, "SupplyChainTradeTransaction", "ApplicableHeaderTradeAgreement", "BuyerTradeParty", "Name"));
    }

    [Theory]
    [InlineData("th-TH")]
    [InlineData("tr-TR")]
    [InlineData("ar-SA")]
    [InlineData("de-DE")]
    public void TheCultureDoesntMatter(string culture)
    {
        var expected = InvoiceCii.Write(InvoiceSample.Create());
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo(culture);
            Assert.Equal(expected, InvoiceCii.Write(InvoiceSample.Create()));
            Assert.Equal("24.11.2026", InvoiceSample.Create().Date);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    private static XElement Read(InvoiceData invoice)
    {
        var root = XDocument.Parse(Encoding.UTF8.GetString(InvoiceCii.Write(invoice)), LoadOptions.PreserveWhitespace).Root!;
        Assert.Equal(Rsm + "CrossIndustryInvoice", root.Name);
        return root;
    }

    // The text of the only element at the path, of which the first two are rsm's.
    private static string Single(XElement root, params string[] path)
    {
        IEnumerable<XElement> found = [root];
        for (var depth = 0; depth < path.Length; depth++)
        {
            var name = (depth == 0 ? Rsm : Ram) + path[depth];
            found = found.Elements(name);
        }

        return Assert.Single(found).Value;
    }

    private static List<(string Rate, string Basis, string Tax)> Taxes(XElement root) =>
        [.. root.Element(Rsm + "SupplyChainTradeTransaction")!.Element(Ram + "ApplicableHeaderTradeSettlement")!.Elements(Ram + "ApplicableTradeTax")
            .Select(tax => (Text(tax, "RateApplicablePercent"), Text(tax, "BasisAmount"), Text(tax, "CalculatedAmount")))];

    private static List<(string Number, string Name, string Quantity, string Unit, string Price, string Rate, string Amount)> Lines(XElement root) =>
        [.. root.Descendants(Ram + "IncludedSupplyChainTradeLineItem").Select(line => (
            Text(line, "LineID"),
            Text(line, "Name"),
            Text(line, "BilledQuantity"),
            (string)line.Descendants(Ram + "BilledQuantity").Single().Attribute("unitCode")!,
            Text(line, "ChargeAmount"),
            Text(line, "RateApplicablePercent"),
            Text(line, "LineTotalAmount")))];

    private static string Text(XElement element, string name) => element.Descendants(Ram + name).Single().Value;
}
