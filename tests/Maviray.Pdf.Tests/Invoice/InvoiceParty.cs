namespace Maviray.Pdf.Tests.Invoice;

/// <summary>A seller or buyer of the driving invoice: synthetic, like all its data.</summary>
internal sealed record InvoiceParty(string Name, string Street, string PostCode, string Town, string Country, string Contact)
{
    /// <summary>The postcode and the town, as the pages print them.</summary>
    public string City => $"{PostCode} {Town}";
}
