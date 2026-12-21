using System.Text;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Invoice;

/// <summary>
/// The P1 layout gate (L-17): the driving invoice, ten pages of it, with every check. The file is saved as
/// <c>InvoiceGatePassesEveryCheck.pdf</c>, with the strings page 1 must copy out beside it as
/// <c>InvoiceGatePassesEveryCheck.txt</c>. <c>docs/qa/checklists/viewer-check.md</c> describes the file for the check by
/// hand. Keep this test's name, the layout and the checklist in step.
/// </summary>
public sealed class InvoiceGateTests
{
    [Fact]
    public void InvoiceGateWithObjectStreamsPassesEveryCheck()
    {
        var plainPath = GeneratedFiles.SaveAs(InvoiceDocument.Create(InvoiceSample.Create(), new FontRegistry().RegisterNotoSans()).ToBytes(), "-without.pdf");
        var packed = InvoiceDocument.Create(InvoiceSample.Create(), new FontRegistry().RegisterNotoSans(), objectStreams: true).ToBytes();

        ObjectStreamsCheck.Check(plainPath, packed, [Renderer.Poppler, Renderer.Pdfium]);
        Assert.Equal(packed, InvoiceDocument.Create(InvoiceSample.Create(), new FontRegistry().RegisterNotoSans(), objectStreams: true).ToBytes());
    }

    [Fact]
    public void InvoiceGatePassesEveryCheck()
    {
        var invoice = InvoiceSample.Create();
        var seen = new List<Diagnostic>();
        var bytes = InvoiceDocument.Create(invoice, new FontRegistry().RegisterNotoSans(), onDiagnostic: seen.Add).ToBytes();
        var path = GeneratedFiles.Save(bytes);
        GeneratedFiles.SaveAs(Encoding.UTF8.GetBytes(string.Join('\n', InvoiceChecks.PageOneStrings(invoice)) + "\n"), ".txt");

        InvoiceChecks.Check(path, invoice);

        // No diagnostic (IM-11), so the totals were kept together (TB-10).
        Assert.Empty(seen);

        // Deterministic: fresh data and a fresh registry give the same bytes.
        Assert.Equal(bytes, InvoiceDocument.Create(InvoiceSample.Create(), new FontRegistry().RegisterNotoSans()).ToBytes());

        // The logo against Pillow's reading, last, so a machine without Pillow runs everything above (IM-11).
        InvoiceChecks.CheckLogoAgainstPillow(path);

        // Its renders against the approved ones (VR-01).
        Renders.Check(path, "invoice", Renderer.Poppler, Renderer.Pdfium);
    }
}
