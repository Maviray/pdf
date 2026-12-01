using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Maviray.Pdf.Tests.Invoice;

/// <summary>
/// The driving invoice as UN/CEFACT CII XML in the EN 16931 profile (E-10), from the data its pages print. It is test code
/// for this invoice and no product: the library takes the caller's XML as it is.
/// </summary>
internal static class InvoiceCii
{
    private const string Guideline = "urn:cen.eu:en16931:2017";

    private static readonly XNamespace Rsm = "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100";
    private static readonly XNamespace Ram = "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100";
    private static readonly XNamespace Udt = "urn:un:unece:uncefact:data:standard:UnqualifiedDataType:100";

    /// <summary>The XML in UTF-8, without line breaks between its elements, so every platform writes the same bytes.</summary>
    public static byte[] Write(InvoiceData invoice)
    {
        var root = new XElement(
            Rsm + "CrossIndustryInvoice",
            new XAttribute(XNamespace.Xmlns + "rsm", Rsm),
            new XAttribute(XNamespace.Xmlns + "ram", Ram),
            new XAttribute(XNamespace.Xmlns + "udt", Udt),
            new XElement(Rsm + "ExchangedDocumentContext", Element("GuidelineSpecifiedDocumentContextParameter", Element("ID", Guideline))),
            new XElement(
                Rsm + "ExchangedDocument",
                Element("ID", invoice.Number),
                Element("TypeCode", "380"),
                Element("IssueDateTime", Date(invoice.IssueDate))),
            new XElement(
                Rsm + "SupplyChainTradeTransaction",
                invoice.Items.Select(Line),
                Agreement(invoice),

                // The pages don't print a delivery date. EN 16931 asks for one, and the issue date is it.
                Element(
                    "ApplicableHeaderTradeDelivery",
                    Element("ActualDeliverySupplyChainEvent", Element("OccurrenceDateTime", Date(invoice.IssueDate)))),
                Settlement(invoice)));
        using var stream = new MemoryStream();
        using (var writer = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false) }))
        {
            new XDocument(root).Save(writer);
        }

        return stream.ToArray();
    }

    private static XElement Line(InvoiceItem item) => Element(
        "IncludedSupplyChainTradeLineItem",
        Element("AssociatedDocumentLineDocument", Element("LineID", item.Position.ToString(CultureInfo.InvariantCulture))),
        Element("SpecifiedTradeProduct", Element("Name", item.Description)),
        Element("SpecifiedLineTradeAgreement", Element("NetPriceProductTradePrice", Element("ChargeAmount", Price(item.UnitPrice)))),
        Element("SpecifiedLineTradeDelivery", Element("BilledQuantity", new XAttribute("unitCode", item.UnitCode), Quantity(item.Quantity))),
        Element(
            "SpecifiedLineTradeSettlement",
            Element("ApplicableTradeTax", Element("TypeCode", "VAT"), Element("CategoryCode", "S"), Element("RateApplicablePercent", Quantity(item.VatRate))),
            Element("SpecifiedTradeSettlementLineMonetarySummation", Element("LineTotalAmount", Amount(item.Net)))));

    private static XElement Agreement(InvoiceData invoice) => Element(
        "ApplicableHeaderTradeAgreement",
        Element(
            "SellerTradeParty",
            Element("Name", invoice.Seller.Name),
            Address(invoice.Seller),
            Element("SpecifiedTaxRegistration", Element("ID", new XAttribute("schemeID", "VA"), invoice.SellerVatId))),
        Element(
            "BuyerTradeParty",
            Element("Name", invoice.Buyer.Name),
            Element("DefinedTradeContact", Element("PersonName", invoice.Buyer.Contact.Replace("z. Hd. ", "", StringComparison.Ordinal))),
            Address(invoice.Buyer)));

    private static XElement Address(InvoiceParty party) => Element(
        "PostalTradeAddress",
        Element("PostcodeCode", party.PostCode),
        Element("LineOne", party.Street),
        Element("CityName", party.Town),
        Element("CountryID", party.Country));

    private static XElement Settlement(InvoiceData invoice) => Element(
        "ApplicableHeaderTradeSettlement",
        Element("InvoiceCurrencyCode", "EUR"),
        Element(
            "SpecifiedTradeSettlementPaymentMeans",
            Element("TypeCode", "58"), // a SEPA credit transfer
            Element("PayeePartyCreditorFinancialAccount", Element("IBANID", invoice.Iban))),
        invoice.VatRates.Select(rate => Element(
            "ApplicableTradeTax",
            Element("CalculatedAmount", Amount(invoice.Vat(rate))),
            Element("TypeCode", "VAT"),
            Element("BasisAmount", Amount(invoice.Items.Where(item => item.VatRate == rate).Sum(item => item.Net))),
            Element("CategoryCode", "S"),
            Element("RateApplicablePercent", Quantity(rate)))),

        // The pages don't print the terms either. EN 16931 asks for them, or for a due date (BR-CO-25).
        Element("SpecifiedTradePaymentTerms", Element("Description", "Zahlbar innerhalb von 14 Tagen ohne Abzug.")),
        Element(
            "SpecifiedTradeSettlementHeaderMonetarySummation",
            Element("LineTotalAmount", Amount(invoice.Net)),
            Element("TaxBasisTotalAmount", Amount(invoice.Net)),
            Element("TaxTotalAmount", new XAttribute("currencyID", "EUR"), Amount(invoice.Gross - invoice.Net)),
            Element("GrandTotalAmount", Amount(invoice.Gross)),
            Element("DuePayableAmount", Amount(invoice.Gross))));

    private static XElement Element(string name, params object[] content) => new(Ram + name, content);

    private static XElement Date(DateOnly date) =>
        new(Udt + "DateTimeString", new XAttribute("format", "102"), date.ToString("yyyyMMdd", CultureInfo.InvariantCulture));

    private static string Amount(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);

    // A price may have more decimals than an amount.
    private static string Price(decimal price) => price.ToString("0.00##", CultureInfo.InvariantCulture);

    private static string Quantity(decimal quantity) => quantity.ToString("0.####", CultureInfo.InvariantCulture);
}
