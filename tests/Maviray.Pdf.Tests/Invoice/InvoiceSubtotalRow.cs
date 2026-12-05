namespace Maviray.Pdf.Tests.Invoice;

/// <summary>
/// A subtotal row of the driving invoice's table (CO-11): its label and the sum of the items' amounts on the pages
/// before, and with <paramref name="throughThisPage"/> on this page too, flush right. The amount stands in a box as wide
/// as the amount column, so both end at the table's right edge (P2.18 plan, ruling 1).
/// </summary>
internal sealed class InvoiceSubtotalRow(string label, bool throughThisPage) : IPageComponent
{
    public void Compose(IContainer container, PageInfo page)
    {
        var amount = page.TallyBefore(InvoiceDocument.SubtotalKey) + (throughThisPage ? page.Tally(InvoiceDocument.SubtotalKey) : 0);
        container.PaddingTop(2).Row(row =>
        {
            row.Flex().AlignRight().Text(label);
            row.Fixed(70).AlignRight().Text(InvoiceAmounts.Format(amount));
        });
    }
}
