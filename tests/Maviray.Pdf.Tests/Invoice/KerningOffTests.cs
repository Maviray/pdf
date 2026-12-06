using System.Security.Cryptography;

namespace Maviray.Pdf.Tests.Invoice;

// KL-04 (P3 kerning, ligatures and benchmarks spec; P3.3 plan, ruling 7): the invoice gate built with kerning off in its
// default style is 0.6.0's file, byte for byte; kerned, it is another.
public sealed class KerningOffTests
{
    [Fact]
    public void KerningOffKeepsTheInvoiceGate()
    {
        var off = InvoiceDocument.Create(InvoiceSample.Create(), new FontRegistry().RegisterNotoSans(), textStyle: style => style.Kerning(false)).ToBytes();
        var on = InvoiceDocument.Create(InvoiceSample.Create(), new FontRegistry().RegisterNotoSans(), textStyle: style => style.Kerning()).ToBytes();

        Assert.Equal("25c3d2ce92a107cde2f1707e8d22e01f6e969b2d8b4326ce8b48abf188ee9733", Convert.ToHexStringLower(SHA256.HashData(off)));
        Assert.NotEqual(off, on);
    }
}
