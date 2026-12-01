using System.Text;

namespace Maviray.Pdf.Tests.EInvoice;

/// <summary>
/// A small invoice as UN/CEFACT CII XML in each of Factur-X's profiles: one line of 100.00 at 19 %, with what the profile
/// needs and nothing else. Mustang accepts it in all five. The data is synthetic, and this is no product code.
/// </summary>
internal static class InvoiceXmlSample
{
    public const string Minimum = "MINIMUM";
    public const string BasicWl = "BASIC WL";
    public const string Basic = "BASIC";
    public const string En16931 = "EN 16931";
    public const string Extended = "EXTENDED";

    private const string Declaration = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n";

    /// <summary>The levels, in the order of the table of E-06.</summary>
    public static IReadOnlyList<string> Levels { get; } = [Minimum, BasicWl, Basic, En16931, Extended];

    /// <summary>The guideline of a level, written here again so the tests don't take it from the code they test.</summary>
    public static string Guideline(string level) => level switch
    {
        Minimum => "urn:factur-x.eu:1p0:minimum",
        BasicWl => "urn:factur-x.eu:1p0:basicwl",
        Basic => "urn:cen.eu:en16931:2017#compliant#urn:factur-x.eu:1p0:basic",
        En16931 => "urn:cen.eu:en16931:2017",
        Extended => "urn:cen.eu:en16931:2017#conformant#urn:factur-x.eu:1p0:extended",
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, "Not a level."),
    };

    /// <summary>The XML in UTF-8, with its declaration.</summary>
    public static byte[] Utf8(string level) => Encoding.UTF8.GetBytes(Declaration + Text(level));

    /// <summary>The XML without a declaration.</summary>
    /// <param name="level">The profile.</param>
    /// <param name="guideline">Another guideline than the profile's, or null.</param>
    /// <param name="grandTotal">The total with tax, which is wrong for anything but 119.00.</param>
    public static string Text(string level, string? guideline = null, string grandTotal = "119.00")
    {
        var full = level != Minimum;
        var lines = level is Basic or En16931 or Extended;
        return "<rsm:CrossIndustryInvoice"
            + " xmlns:rsm=\"urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100\""
            + " xmlns:ram=\"urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100\""
            + " xmlns:udt=\"urn:un:unece:uncefact:data:standard:UnqualifiedDataType:100\">"
            + "<rsm:ExchangedDocumentContext><ram:GuidelineSpecifiedDocumentContextParameter>"
            + $"<ram:ID>{guideline ?? Guideline(level)}</ram:ID>"
            + "</ram:GuidelineSpecifiedDocumentContextParameter></rsm:ExchangedDocumentContext>"
            + "<rsm:ExchangedDocument><ram:ID>RE-1</ram:ID><ram:TypeCode>380</ram:TypeCode><ram:IssueDateTime>"
            + "<udt:DateTimeString format=\"102\">20261124</udt:DateTimeString></ram:IssueDateTime></rsm:ExchangedDocument>"
            + "<rsm:SupplyChainTradeTransaction>"
            + (lines ? Line : "")
            + "<ram:ApplicableHeaderTradeAgreement>"
            + "<ram:SellerTradeParty><ram:Name>Maviray GmbH</ram:Name>"
            + (full ? Address : "<ram:PostalTradeAddress><ram:CountryID>DE</ram:CountryID></ram:PostalTradeAddress>")
            + "<ram:SpecifiedTaxRegistration><ram:ID schemeID=\"VA\">DE999999999</ram:ID></ram:SpecifiedTaxRegistration></ram:SellerTradeParty>"
            + $"<ram:BuyerTradeParty><ram:Name>Käufer GmbH</ram:Name>{(full ? Address : "")}</ram:BuyerTradeParty>"
            + "</ram:ApplicableHeaderTradeAgreement>"
            + $"<ram:ApplicableHeaderTradeDelivery>{(full ? Delivery : "")}</ram:ApplicableHeaderTradeDelivery>"
            + "<ram:ApplicableHeaderTradeSettlement><ram:InvoiceCurrencyCode>EUR</ram:InvoiceCurrencyCode>"
            + (full ? PaymentTaxAndTerms : "")
            + "<ram:SpecifiedTradeSettlementHeaderMonetarySummation>"
            + (full ? "<ram:LineTotalAmount>100.00</ram:LineTotalAmount>" : "")
            + "<ram:TaxBasisTotalAmount>100.00</ram:TaxBasisTotalAmount><ram:TaxTotalAmount currencyID=\"EUR\">19.00</ram:TaxTotalAmount>"
            + $"<ram:GrandTotalAmount>{grandTotal}</ram:GrandTotalAmount><ram:DuePayableAmount>{grandTotal}</ram:DuePayableAmount>"
            + "</ram:SpecifiedTradeSettlementHeaderMonetarySummation></ram:ApplicableHeaderTradeSettlement>"
            + "</rsm:SupplyChainTradeTransaction></rsm:CrossIndustryInvoice>";
    }

    private const string Address =
        "<ram:PostalTradeAddress><ram:PostcodeCode>50672</ram:PostcodeCode><ram:LineOne>Hohenzollernring 72</ram:LineOne>"
        + "<ram:CityName>Köln</ram:CityName><ram:CountryID>DE</ram:CountryID></ram:PostalTradeAddress>";

    private const string Delivery =
        "<ram:ActualDeliverySupplyChainEvent><ram:OccurrenceDateTime><udt:DateTimeString format=\"102\">20261124</udt:DateTimeString>"
        + "</ram:OccurrenceDateTime></ram:ActualDeliverySupplyChainEvent>";

    private const string Tax =
        "<ram:TypeCode>VAT</ram:TypeCode><ram:CategoryCode>S</ram:CategoryCode><ram:RateApplicablePercent>19</ram:RateApplicablePercent>";

    private const string Line =
        "<ram:IncludedSupplyChainTradeLineItem><ram:AssociatedDocumentLineDocument><ram:LineID>1</ram:LineID></ram:AssociatedDocumentLineDocument>"
        + "<ram:SpecifiedTradeProduct><ram:Name>Wartung</ram:Name></ram:SpecifiedTradeProduct>"
        + "<ram:SpecifiedLineTradeAgreement><ram:NetPriceProductTradePrice><ram:ChargeAmount>100.00</ram:ChargeAmount>"
        + "</ram:NetPriceProductTradePrice></ram:SpecifiedLineTradeAgreement>"
        + "<ram:SpecifiedLineTradeDelivery><ram:BilledQuantity unitCode=\"HUR\">1</ram:BilledQuantity></ram:SpecifiedLineTradeDelivery>"
        + "<ram:SpecifiedLineTradeSettlement><ram:ApplicableTradeTax>" + Tax + "</ram:ApplicableTradeTax>"
        + "<ram:SpecifiedTradeSettlementLineMonetarySummation><ram:LineTotalAmount>100.00</ram:LineTotalAmount>"
        + "</ram:SpecifiedTradeSettlementLineMonetarySummation></ram:SpecifiedLineTradeSettlement></ram:IncludedSupplyChainTradeLineItem>";

    private const string PaymentTaxAndTerms =
        "<ram:SpecifiedTradeSettlementPaymentMeans><ram:TypeCode>58</ram:TypeCode><ram:PayeePartyCreditorFinancialAccount>"
        + "<ram:IBANID>DE89370400440532013000</ram:IBANID></ram:PayeePartyCreditorFinancialAccount></ram:SpecifiedTradeSettlementPaymentMeans>"
        + "<ram:ApplicableTradeTax><ram:CalculatedAmount>19.00</ram:CalculatedAmount><ram:TypeCode>VAT</ram:TypeCode>"
        + "<ram:BasisAmount>100.00</ram:BasisAmount><ram:CategoryCode>S</ram:CategoryCode><ram:RateApplicablePercent>19</ram:RateApplicablePercent>"
        + "</ram:ApplicableTradeTax><ram:SpecifiedTradePaymentTerms><ram:Description>Zahlbar in 14 Tagen.</ram:Description></ram:SpecifiedTradePaymentTerms>";
}
