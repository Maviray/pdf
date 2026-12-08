using System.Security.Cryptography;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Invoice;

// KL-04 (P3 kerning, ligatures and benchmarks spec; P3.3 plan, ruling 7; P3.4 plan, ruling 9): the invoice gate built with
// kerning and ligatures off in its default style is 0.6.0's file, byte for byte; kerned, it is another. Its text holds no
// ff, fi or fl, so ligatures alone don't change it. The hash is a development build's (issue #147).
public sealed class ShapingOffTests
{
    [Fact]
    public void ShapingOffKeepsTheInvoiceGate()
    {
        var off = InvoiceDocument.Create(InvoiceSample.Create(), new FontRegistry().RegisterNotoSans(), textStyle: style => style.Kerning(false).Ligatures(false)).ToBytes();
        var on = InvoiceDocument.Create(InvoiceSample.Create(), new FontRegistry().RegisterNotoSans(), textStyle: style => style.Kerning()).ToBytes();

        Assert.NotEqual(off, on);
        DevelopmentBuild.SkipUnless();
        Assert.Equal("25c3d2ce92a107cde2f1707e8d22e01f6e969b2d8b4326ce8b48abf188ee9733", Convert.ToHexStringLower(SHA256.HashData(off)));
    }

    // With the default style, which kerns and ligates (RG-01), the invoice built twice gives the same bytes (Review Focus
    // 5), and they aren't the shaping-off file's.
    [Fact]
    public void AShapedInvoiceIsDeterministic()
    {
        var first = InvoiceDocument.Create(InvoiceSample.Create(), new FontRegistry().RegisterNotoSans()).ToBytes();
        var second = InvoiceDocument.Create(InvoiceSample.Create(), new FontRegistry().RegisterNotoSans()).ToBytes();
        var off = InvoiceDocument.Create(InvoiceSample.Create(), new FontRegistry().RegisterNotoSans(), textStyle: style => style.Kerning(false).Ligatures(false)).ToBytes();

        Assert.Equal(first, second);
        Assert.NotEqual(off, first);
    }
}
