using System.Security.Cryptography;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Invoice;

// KL-04 (P3 kerning, ligatures and benchmarks spec; P3.3 plan, ruling 7; P3.4 plan, ruling 9): the invoice gate built with
// kerning and ligatures off in its default style is 0.6.0's file, but for the hidden colours of its logo, which are filled in
// since 0.15.0 (P5 accessible PDF spec, IM-13); kerned, it is another. Its text holds no ff, fi or fl, so ligatures alone
// don't change it. The hash is a development build's (issue #147).
public sealed class ShapingOffTests
{
    [Fact]
    public void ShapingOffKeepsTheInvoiceGate()
    {
        var off = InvoiceDocument.Create(InvoiceSample.Create(), new FontRegistry().RegisterNotoSans(), textStyle: style => style.Kerning(false).Ligatures(false)).ToBytes();
        var on = InvoiceDocument.Create(InvoiceSample.Create(), new FontRegistry().RegisterNotoSans(), textStyle: style => style.Kerning()).ToBytes();

        Assert.NotEqual(off, on);
        DevelopmentBuild.SkipUnless();
        Assert.Equal("3e73c08412b25dcbf3f0f903d273c14f61666c94e953cbf0a8cddc39b7aad739", Convert.ToHexStringLower(SHA256.HashData(off)));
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
