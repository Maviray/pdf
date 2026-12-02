namespace Maviray.Pdf.Tests.Invoice;

/// <summary>A line item: its position, description, quantity and unit, unit price and VAT rate in percent.</summary>
internal sealed record InvoiceItem(int Position, string Description, decimal Quantity, string Unit, decimal UnitPrice, int VatRate)
{
    /// <summary>The unit's code of UN/ECE Recommendation 20 or 21, which the e-invoice's XML uses.</summary>
    public string UnitCode => Unit switch
    {
        "Std." => "HUR",
        "Stk." or "Heft" => "H87",
        "Tag" => "DAY",
        "Seite" => "ZP",
        "km" => "KMT",
        _ => throw new InvalidOperationException($"The unit '{Unit}' has no code."),
    };

    /// <summary>The net amount, rounded to the cent.</summary>
    public decimal Net => Math.Round(Quantity * UnitPrice, 2, MidpointRounding.AwayFromZero);
}
