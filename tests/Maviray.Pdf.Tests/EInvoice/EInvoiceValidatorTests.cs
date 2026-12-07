using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Text;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.EInvoice;

// E-invoices against the validators (E-09): Mustang for the invoice, veraPDF for PDF/A-3b, and qpdf and poppler, which take
// the XML out again.
public sealed class EInvoiceValidatorTests
{
    private static readonly FontRegistry Fonts = new FontRegistry()
        .Register("Noto Sans", File.ReadAllBytes(TestFonts.NotoSansPath("Regular")))
        .Register("Noto Sans", File.ReadAllBytes(TestFonts.NotoSansPath("Bold")));

    public static TheoryData<string> Levels => [.. InvoiceXmlSample.Levels];

    [Theory]
    [MemberData(nameof(Levels))]
    public void EachProfilePasses(string level)
    {
        var xml = InvoiceXmlSample.Utf8(level);

        var path = Check(xml, CompressionLevel.Optimal, $"-{level.Replace(' ', '-')}", document => document.EInvoice(xml));

        Assert.Equal([("factur-x.xml", Convert.ToHexString(xml))], Files(path));
    }

    [Fact]
    public void AnEInvoiceWithAttachmentsPasses()
    {
        var xml = Encoding.Latin1.GetBytes(
            "<?xml version=\"1.0\" encoding=\"ISO-8859-1\"?>" + InvoiceXmlSample.Text(InvoiceXmlSample.En16931));
        Assert.Contains((byte)0xF6, xml); // the ö of Köln, as one byte

        var path = Check(xml, CompressionLevel.NoCompression, "", document => document
            .Attachment("Ağrı – Счёт.txt", "hello"u8.ToArray(), file => file.MimeType("text/plain").Relationship(AttachmentRelationship.Supplement))
            .EInvoice(xml)
            .Attachment("Positionen.xml", "<Positionen/>"u8.ToArray(), file => file.MimeType("text/xml").Relationship(AttachmentRelationship.Supplement))
            .Attachment("Leistungsnachweis.pdf", Inner(), file => file.MimeType("application/pdf").Relationship(AttachmentRelationship.Supplement)));

        var files = Files(path).ToDictionary(file => file.Name, file => file.Content, StringComparer.Ordinal);
        Assert.Equal(4, files.Count);
        Assert.Equal(Convert.ToHexString(xml), files["factur-x.xml"]);

        // RG-02, the P3.5 review's Important 2: the PDF/A-3 file carries ligatures, so its ToUnicode maps a CID to
        // several letters, and veraPDF and Mustang accept it.
        Assert.Matches("<[0-9A-F]{4}> <006600660069>", Encoding.Latin1.GetString(File.ReadAllBytes(path)));
    }

    // As an XmlWriter on Windows writes it to a file: a byte-order mark, indented, and lines that end with CR and LF.
    [Fact]
    public void AnEInvoiceOfAnotherFormPasses()
    {
        var text = InvoiceXmlSample.Text(InvoiceXmlSample.En16931).Replace("><", ">\r\n  <", StringComparison.Ordinal);
        byte[] xml = [.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes($"<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n{text}\r\n\r\n")];

        var path = Check(xml, CompressionLevel.Optimal, "", document => document.EInvoice(xml));

        Assert.Equal([("factur-x.xml", Convert.ToHexString(xml))], Files(path));
    }

    private static string Check(byte[] xml, CompressionLevel level, string suffix, Action<DocumentBuilder> attach, [CallerMemberName] string name = "")
    {
        var path = GeneratedFiles.SaveAs(Invoice(level, attach).ToBytes(), suffix + ".pdf", name: name);
        Qpdf.Check(path);
        VeraPdf.Check(path, "3b");
        Mustang.Check(path, xml);
        return path;
    }

    private static Document Invoice(CompressionLevel level, Action<DocumentBuilder> attach) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Compression(level));
        document.Metadata(metadata => metadata.Title("Rechnung RE-1").Author("Maviray GmbH").Language("de-DE"));
        attach(document);
        document.Page(page =>
        {
            page.Margin(2, Unit.Centimetre);
            page.Header().Text("Maviray GmbH").Bold();
            page.Content().Column(column =>
            {
                column.Item().Text("Käufer GmbH, Yağız İğdır, Наталья Ковалёва");

                // Ligatures, with the default style, so the PDF/A file's ToUnicode maps a CID to several letters (RG-02;
                // the P3.5 review's Important 2).
                column.Item().Text("Hoffmann Beschaffung: offizielle Pflege");
                column.Item().BorderBottom(1, Color.Black).Row(row =>
                {
                    row.Flex().Text("Wartung").Bold();
                    row.Fixed(80).AlignRight().Text("100,00 €");
                });
                column.Item().AlignRight().Text("119,00 €").Bold();
            });
            page.Footer().AlignCenter().Text(text =>
            {
                text.PageNumber();
                text.Span(" / ");
                text.PageCount();
            });
        });
    });

    private static byte[] Inner() => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Compression(CompressionLevel.NoCompression));
        document.Page(page => page.Content().Text("Leistungsnachweis"));
    }).ToBytes();

    private static IEnumerable<(string Name, string Content)> Files(string path) =>
        EmbeddedFile.ReadAll(path).Select(file => (file.Name, Convert.ToHexString(file.Content)));
}
