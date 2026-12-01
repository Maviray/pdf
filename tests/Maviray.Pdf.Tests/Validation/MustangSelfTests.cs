using System.IO.Compression;
using System.Text;
using Maviray.Pdf.Tests.EInvoice;
using Maviray.Pdf.Writer;
using Xunit.Sdk;

namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// Proves that the Mustang helper can fail, beside <see cref="ValidatorSelfTests"/> and not in it, because a run takes
/// four seconds. Each test locates Mustang first, so a missing one skips it instead of satisfying the assertion.
/// </summary>
public sealed class MustangSelfTests
{
    [Fact]
    public void MustangAcceptsAnEInvoice()
    {
        Mustang.Locate();

        Mustang.Check(GeneratedFiles.Save(EInvoice()));
    }

    [Fact]
    public void MustangRejectsAWrongTotal()
    {
        Mustang.Locate();
        var xml = Encoding.UTF8.GetBytes(InvoiceXmlSample.Text(InvoiceXmlSample.En16931, grandTotal: "120.00"));

        var report = Rejected(GeneratedFiles.Save(EInvoice(xml)));

        Assert.Contains(report.Errors, error => error.Contains("BR-CO-15", StringComparison.Ordinal));
    }

    // Its exit code is 0 for this one, so only the summary of the PDF's part can fail it.
    [Fact]
    public void MustangRejectsANonsenseConformanceLevel()
    {
        Mustang.Locate();
        var file = Encoding.Latin1.GetString(EInvoice());
        const string Level = "<fx:ConformanceLevel>EN 16931</fx:ConformanceLevel>";
        Assert.Contains(Level, file, StringComparison.Ordinal);

        var report = Rejected(GeneratedFiles.Save(Encoding.Latin1.GetBytes(
            file.Replace(Level, "<fx:ConformanceLevel>NONSENSE</fx:ConformanceLevel>", StringComparison.Ordinal))));

        Assert.Equal(["invalid", "valid", "valid"], report.Summaries);
    }

    [Fact]
    public void MustangRejectsAFileWithoutFacturXMetadata()
    {
        Mustang.Locate();

        Rejected(GeneratedFiles.Save(EInvoice(facturX: false)));
    }

    [Fact]
    public void MustangRejectsAFileWithoutXml()
    {
        Mustang.Locate();

        Rejected(GeneratedFiles.Save(EInvoice(attached: false)));
    }

    [Fact]
    public void MustangRejectsAFileThatIsNotAPdf()
    {
        Mustang.Locate();

        Rejected(GeneratedFiles.Save("not a pdf"u8.ToArray()));
    }

    private static MustangReport Rejected(string path)
    {
        var report = Mustang.Validate(path);
        Assert.False(report.Passes);
        Assert.ThrowsAny<XunitException>(() => Mustang.Check(path, report));
        return report;
    }

    // A blank page, uncompressed, so the metadata can be changed as text.
    private static byte[] EInvoice(byte[]? xml = null, bool facturX = true, bool attached = true)
    {
        var profile = FacturXProfile.Find(InvoiceXmlSample.Guideline(InvoiceXmlSample.En16931))!;
        var attachment = new PdfAttachment(
            FacturXProfile.FileName,
            xml ?? InvoiceXmlSample.Utf8(InvoiceXmlSample.En16931),
            "text/xml",
            "Factur-X invoice",
            AttachmentRelationship.Alternative,
            new DateTimeOffset(2026, 11, 24, 9, 0, 0, TimeSpan.Zero));
        using var stream = new MemoryStream();
        var options = new PdfWriterOptions
        {
            CompressionLevel = CompressionLevel.NoCompression,
            Conformance = PdfConformance.PdfA3b,
            FacturX = facturX ? profile : null,
            Attachments = attached ? [attachment] : [],
        };
        using (var document = new PdfDocumentWriter(stream, options))
        {
            document.EndPage(document.BeginPage(595, 842));
            document.Close();
        }

        return stream.ToArray();
    }
}
