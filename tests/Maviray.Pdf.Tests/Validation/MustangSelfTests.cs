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
    private static readonly byte[] Xml = InvoiceXmlSample.Utf8(InvoiceXmlSample.En16931);

    [Fact]
    public void MustangAcceptsAnEInvoice()
    {
        Mustang.Locate();

        Mustang.Check(GeneratedFiles.Save(EInvoice()), Xml);
    }

    [Fact]
    public void MustangExtractsTheXml()
    {
        Mustang.Locate();
        var latin1 = Encoding.Latin1.GetBytes(
            "<?xml version=\"1.0\" encoding=\"ISO-8859-1\"?>\r\n" + InvoiceXmlSample.Text(InvoiceXmlSample.En16931) + "\n\n");

        Assert.Equal(Xml, Mustang.Extract(GeneratedFiles.SaveAs(EInvoice(), "-utf8.pdf")));
        Assert.Equal(latin1, Mustang.Extract(GeneratedFiles.SaveAs(EInvoice(latin1), "-latin1.pdf")));
    }

    // Mustang reads the XML of another invoice, says that all is valid, and names the right profile. Only the XML it reads
    // shows it. DocumentBuilder refuses such names beside an e-invoice (E-06), and the writer, which this test uses, doesn't.
    [Fact]
    public void AnotherInvoicesXmlIsNoticed()
    {
        Mustang.Locate();
        var other = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(Xml).Replace("RE-1", "RE-2", StringComparison.Ordinal));
        var path = GeneratedFiles.Save(EInvoice(others: Attached("xrechnung.xml", other)));

        Assert.Equal(["valid", "valid", "valid"], Mustang.Validate(path).Summaries);
        Assert.Equal(other, Mustang.Extract(path));
        var error = Assert.ThrowsAny<XunitException>(() => Mustang.Check(path, Xml));
        Assert.Contains(
            $"reads another XML than the one given from {path}: {Xml.Length} bytes and not {Xml.Length}. "
            + $"The first difference is at {Xml.AsSpan().IndexOf("RE-1"u8) + 3}.",
            error.Message,
            StringComparison.Ordinal);
    }

    // The other names E-06 reserves.
    [Theory]
    [InlineData("zugferd-invoice.xml")]
    [InlineData("order-x.xml")]
    public void MustangReadsTheLastInvoiceItFinds(string name)
    {
        Mustang.Locate();
        var other = "<a/>"u8.ToArray();
        var path = GeneratedFiles.SaveAs(EInvoice(others: Attached(name, other)), $"-{name}.pdf");

        Assert.Equal(other, Mustang.Extract(path));
        Assert.ThrowsAny<XunitException>(() => Mustang.CheckXml(path, Xml));
    }

    // An XML that differs in its last byte only, or that the other one starts with.
    [Fact]
    public void AnyOtherXmlIsNoticed()
    {
        Mustang.Locate();
        var path = GeneratedFiles.Save(EInvoice());
        (byte[] Other, int Difference)[] others =
        [
            ([.. Xml[..^1], (byte)' '], Xml.Length - 1),
            (Xml[..^1], Xml.Length - 1),
            ([.. Xml, (byte)'\n'], Xml.Length),
        ];

        Mustang.CheckXml(path, Xml);
        foreach (var (other, difference) in others)
        {
            Assert.EndsWith(
                $"The first difference is at {difference}.",
                Assert.ThrowsAny<XunitException>(() => Mustang.CheckXml(path, other)).Message,
                StringComparison.Ordinal);
        }
    }

    [Fact]
    public void AFileWithoutXmlHasNothingToExtract()
    {
        Mustang.Locate();
        var path = GeneratedFiles.Save(EInvoice(attached: false));

        Assert.Contains("took no XML out of", Assert.ThrowsAny<XunitException>(() => Mustang.Extract(path)).Message, StringComparison.Ordinal);
    }

    // With the right XML, the verdicts still count.
    [Fact]
    public void AnInvalidFileFailsWithItsOwnXml()
    {
        Mustang.Locate();
        var xml = Encoding.UTF8.GetBytes(InvoiceXmlSample.Text(InvoiceXmlSample.En16931, grandTotal: "120.00"));
        var path = GeneratedFiles.Save(EInvoice(xml));

        Assert.Equal(xml, Mustang.Extract(path));
        Mustang.CheckXml(path, xml);
        Assert.Contains("Mustang doesn't accept", Assert.ThrowsAny<XunitException>(() => Mustang.Check(path, xml)).Message, StringComparison.Ordinal);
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

    private static PdfAttachment Attached(string name, byte[] xml) => new(
        name,
        xml,
        "text/xml",
        "Factur-X invoice",
        AttachmentRelationship.Alternative,
        new DateTimeOffset(2026, 11, 24, 9, 0, 0, TimeSpan.Zero));

    // A blank page, uncompressed, so the metadata can be changed as text.
    private static byte[] EInvoice(byte[]? xml = null, bool facturX = true, bool attached = true, params PdfAttachment[] others)
    {
        var profile = FacturXProfile.Find(InvoiceXmlSample.Guideline(InvoiceXmlSample.En16931))!;
        using var stream = new MemoryStream();
        var options = new PdfWriterOptions
        {
            CompressionLevel = CompressionLevel.NoCompression,
            Conformance = PdfConformance.PdfA3b,
            FacturX = facturX ? profile : null,
            Attachments = attached ? [Attached(FacturXProfile.FileName, xml ?? Xml), .. others] : [],
        };
        using (var document = new PdfDocumentWriter(stream, options))
        {
            document.EndPage(document.BeginPage(595, 842));
            document.Close();
        }

        return stream.ToArray();
    }
}
