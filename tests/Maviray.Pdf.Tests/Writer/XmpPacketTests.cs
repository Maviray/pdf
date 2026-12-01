using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Writer;

// The XMP packet (E-02): which properties it has, in which order and form, and that every text reads back unchanged.
public sealed class XmpPacketTests
{
    private static readonly XNamespace Rdf = "http://www.w3.org/1999/02/22-rdf-syntax-ns#";

    private static readonly PdfDocumentInfo Full = MetadataTests.Full;

    [Fact]
    public void TheWholePacket() => Assert.Equal(
        "<?xpacket begin=\"\uFEFF\" id=\"W5M0MpCehiHzreSzNTczkc9d\"?><x:xmpmeta xmlns:x=\"adobe:ns:meta/\">"
        + "<rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">"
        + "<rdf:Description rdf:about=\"\" xmlns:dc=\"http://purl.org/dc/elements/1.1/\">"
        + "<dc:title><rdf:Alt><rdf:li xml:lang=\"x-default\">Fatura – Счёт № 42</rdf:li></rdf:Alt></dc:title>"
        + "<dc:description><rdf:Alt><rdf:li xml:lang=\"x-default\">Rechnung</rdf:li></rdf:Alt></dc:description>"
        + "<dc:creator><rdf:Seq><rdf:li>Ayşe Yılmaz</rdf:li></rdf:Seq></dc:creator>"
        + "<dc:language><rdf:Bag><rdf:li>tr-TR</rdf:li></rdf:Bag></dc:language></rdf:Description>"
        + "<rdf:Description rdf:about=\"\" xmlns:pdf=\"http://ns.adobe.com/pdf/1.3/\">"
        + "<pdf:Keywords>Rechnung, November</pdf:Keywords>"
        + $"<pdf:Producer>Maviray.Pdf {PackageVersion.Value}</pdf:Producer></rdf:Description>"
        + "<rdf:Description rdf:about=\"\" xmlns:xmp=\"http://ns.adobe.com/xap/1.0/\">"
        + "<xmp:CreatorTool>Maviray.Pdf.Tests</xmp:CreatorTool>"
        + "<xmp:CreateDate>2026-11-23T14:05:00+01:00</xmp:CreateDate></rdf:Description>"
        + "</rdf:RDF></x:xmpmeta><?xpacket end=\"w\"?>",
        Text(XmpPacket.Write(Full, "tr-TR")));

    [Fact]
    public void WithNothingSetOnlyTheProducerIsWritten() => Assert.Equal(
        "<?xpacket begin=\"\uFEFF\" id=\"W5M0MpCehiHzreSzNTczkc9d\"?><x:xmpmeta xmlns:x=\"adobe:ns:meta/\">"
        + "<rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">"
        + $"<rdf:Description rdf:about=\"\" xmlns:pdf=\"http://ns.adobe.com/pdf/1.3/\"><pdf:Producer>Maviray.Pdf {PackageVersion.Value}</pdf:Producer></rdf:Description>"
        + "</rdf:RDF></x:xmpmeta><?xpacket end=\"w\"?>",
        Text(XmpPacket.Write(PdfDocumentInfo.None, null)));

    // Each property is written when its own value is set, and not for another's.
    [Theory]
    [InlineData("title")]
    [InlineData("description")]
    [InlineData("creator")]
    [InlineData("language")]
    [InlineData("Keywords")]
    [InlineData("CreatorTool")]
    [InlineData("CreateDate")]
    public void EachPropertyIsWrittenAlone(string name)
    {
        var info = new PdfDocumentInfo(
            name == "title" ? "x" : null, name == "creator" ? "x" : null, name == "description" ? "x" : null,
            name == "Keywords" ? "x" : null, name == "CreatorTool" ? "x" : null, name == "CreateDate" ? Full.CreationDate : null);

        var properties = Properties(XmpPacket.Write(info, name == "language" ? "x" : null));

        Assert.Equal(new[] { name, "Producer" }.Order(StringComparer.Ordinal), properties.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("a\rb\nc\r\nd\te")]
    [InlineData("<a> & </a> ]]> \"b\" 'c'")]
    [InlineData("<?xpacket end=\"w\"?>")]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\n")]
    [InlineData("  x  ")]
    [InlineData("\u007F\u0085\u2028\uFDD0\uFFFD")]
    [InlineData("Fatura – Счёт № 42 \U0001F600\U0001FFFE")]
    public void ATextReadsBackUnchanged(string text)
    {
        var packet = XmpPacket.Write(new PdfDocumentInfo(text, text, text, text, text, null), null);

        Assert.All(new[] { "title", "description", "creator", "Keywords", "CreatorTool" }, name => Assert.Equal(text, Value(packet, name)));
        Assert.Single(Regex.Matches(Text(packet), Regex.Escape("<?xpacket end=")));
        Assert.DoesNotContain((byte)'\r', packet);
    }

    // The PDF/A identification comes first, before dc (E-02).
    [Theory]
    [InlineData(PdfConformance.PdfA2b, "2")]
    [InlineData(PdfConformance.PdfA3b, "3")]
    public void AConformanceIsIdentifiedFirst(PdfConformance conformance, string part) => Assert.Contains(
        "<rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">"
        + "<rdf:Description rdf:about=\"\" xmlns:pdfaid=\"http://www.aiim.org/pdfa/ns/id/\">"
        + $"<pdfaid:part>{part}</pdfaid:part><pdfaid:conformance>B</pdfaid:conformance></rdf:Description>"
        + "<rdf:Description rdf:about=\"\" xmlns:dc=",
        Text(XmpPacket.Write(Full, "tr-TR", conformance)),
        StringComparison.Ordinal);

    // The caller cleans the values. One that wasn't must stop the save, rather than give a packet nothing can read.
    [Fact]
    public void ATextXmlCantHoldThrows()
    {
        string[] texts = ["\0", "\u0001", "\u001F", "\uFFFE", "\uFFFF", "a" + (char)0xD83D, (char)0xDE00 + "a"];
        Assert.All(texts, text =>
        {
            Assert.Throws<ArgumentException>(() => XmpPacket.Write(PdfDocumentInfo.None with { Title = text }, null));
            Assert.Throws<ArgumentException>(() => XmpPacket.Write(PdfDocumentInfo.None with { Keywords = text }, null));
            Assert.Throws<ArgumentException>(() => XmpPacket.Write(PdfDocumentInfo.None, text));
        });
    }

    [Theory]
    [InlineData(1, 0, "2026-11-23T14:05:00+01:00")]
    [InlineData(-5, -30, "2026-11-23T14:05:00-05:30")]
    [InlineData(0, 0, "2026-11-23T14:05:00Z")]
    public void TheDateFormat(int hours, int minutes, string expected)
    {
        var date = new DateTimeOffset(2026, 11, 23, 14, 5, 0, 987, new TimeSpan(hours, minutes, 0));

        Assert.Equal(expected, Value(XmpPacket.Write(PdfDocumentInfo.None with { CreationDate = date }, null), "CreateDate"));
    }

    [Theory]
    [InlineData("th-TH")]
    [InlineData("ar-SA")]
    [InlineData("fi-FI")]
    public void TheCultureChangesNothing(string culture)
    {
        var expected = XmpPacket.Write(Full, "tr-TR");
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo(culture);
            Assert.Equal(expected, XmpPacket.Write(Full, "tr-TR"));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    /// <summary>The text of the packet's one element with the local name <paramref name="name"/>.</summary>
    internal static string Value(byte[] packet, string name) =>
        Assert.Single(Parse(packet).Descendants(), element => element.Name.LocalName == name).Value;

    private static IEnumerable<string> Properties(byte[] packet) =>
        Parse(packet).Descendants(Rdf + "Description").Elements().Select(element => element.Name.LocalName);

    private static XDocument Parse(byte[] packet) => XDocument.Parse(Text(packet), LoadOptions.PreserveWhitespace);

    private static string Text(byte[] packet) => Encoding.UTF8.GetString(packet);
}
