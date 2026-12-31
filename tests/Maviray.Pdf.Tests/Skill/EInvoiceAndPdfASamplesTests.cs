using Maviray.Pdf.Tests.EInvoice;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Skill;

// The samples of the skill's page on e-invoices, PDF/A, attachments, metadata and diagnostics, and what the page says about
// them.
public sealed class EInvoiceAndPdfASamplesTests
{
    [Fact]
    public void AnEInvoiceIsPdfAWithTheXmlInIt()
    {
        FontRegistry.Default.RegisterNotoSans();
        var xml = InvoiceXmlSample.Utf8(InvoiceXmlSample.En16931);

        // skill begin: e-invoice
        var invoice = Document.Create(document =>
        {
            document.EInvoice(xml);
            document.Metadata(metadata => metadata.Title("Invoice 2026-0042").Language("en"));
            document.Page(page =>
            {
                page.Margin(50);
                page.Content().Text("Invoice 2026-0042").FontSize(20);
            });
        });
        // skill end: e-invoice

        var path = GeneratedFiles.Save(invoice.ToBytes());
        Qpdf.Check(path);
        VeraPdf.Check(path, "3b");
        Assert.Equal(["factur-x.xml"], Qpdf.AttachmentNames(path));
    }

    [Fact]
    public void AnAttachmentIsDescribed()
    {
        var csv = "meter;reading\n1;4711\n"u8.ToArray();

        var path = SampleDocument.Save(document =>
        {
            // skill begin: attachment
            document.Attachment("readings.csv", csv, file => file
                .MimeType("text/csv")
                .Description("The meter readings behind the invoice")
                .Relationship(AttachmentRelationship.Data));
            // skill end: attachment

            document.Page(page => page.Content().Text("Your readings are attached."));
        });

        var file = Assert.Single(EmbeddedFile.ReadAll(path));
        Assert.Equal(["readings.csv"], Qpdf.AttachmentNames(path));
        Assert.Equal(csv, file.Content);
    }

    [Fact]
    public void AnArchivedDocumentIsPdfA()
    {
        var path = SampleDocument.Save(document =>
        {
            // skill begin: pdf-a
            document.Settings(settings => settings.Conformance(PdfConformance.PdfA2b));
            // skill end: pdf-a

            document.Page(page => page.Content().Text("For the archive"));
        });

        VeraPdf.Check(path, "2b");
    }

    [Fact]
    public void TheMetadataSayWhatTheDocumentIs()
    {
        var path = SampleDocument.Save(document =>
        {
            // skill begin: metadata
            document.Metadata(metadata => metadata
                .Title("Annual report 2026")
                .Author("Example Ltd")
                .Subject("Results and outlook")
                .Keywords("report, 2026")
                .Creator("Reporting service")
                .Language("en-GB"));
            // skill end: metadata

            document.Page(page => page.Content().Text("Annual report"));
        });

        var catalog = PdfNavigation.Catalog(path);
        Assert.Equal("u:en-GB", catalog.GetProperty("/Lang").GetString());
        Assert.True(catalog.GetProperty("/ViewerPreferences").GetProperty("/DisplayDocTitle").GetBoolean());
    }

    [Fact]
    public void ADiagnosticSaysWhatWentWrong()
    {
        FontRegistry.Default.RegisterNotoSans();

        // skill begin: diagnostics
        var warnings = new List<Diagnostic>();

        var checklist = Document.Create(document =>
        {
            document.Settings(settings => settings.OnDiagnostic(warnings.Add));
            document.Page(page => page.Content().Text("Done \u2713"));
        });

        var pdf = checklist.ToBytes();
        // skill end: diagnostics

        Qpdf.Check(GeneratedFiles.Save(pdf));
        var warning = Assert.Single(warnings);
        Assert.Equal(DiagnosticKind.MissingGlyph, warning.Kind);
        Assert.Equal("Page 1 > Content > Text", warning.ElementPath);
    }
}
