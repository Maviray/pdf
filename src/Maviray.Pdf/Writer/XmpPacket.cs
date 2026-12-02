using System.Globalization;
using System.Text;
using System.Xml;

namespace Maviray.Pdf.Writer;

/// <summary>
/// The XMP metadata packet (spec E-02): the document information and the language as RDF, in one line of UTF-8 without
/// padding. The same values give the same bytes on every platform and under every culture (E-07).
/// </summary>
internal static class XmpPacket
{
    internal const string RdfNamespace = "http://www.w3.org/1999/02/22-rdf-syntax-ns#";
    private const string IdentificationNamespace = "http://www.aiim.org/pdfa/ns/id/";
    private const string DublinCoreNamespace = "http://purl.org/dc/elements/1.1/";
    private const string PdfNamespace = "http://ns.adobe.com/pdf/1.3/";
    private const string XmpNamespace = "http://ns.adobe.com/xap/1.0/";

    // A carriage return is written as a character reference, because a reader turns a raw one into a line feed. The
    // default would also turn every line break into the platform's own.
    private static readonly XmlWriterSettings Settings = new()
    {
        Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
        OmitXmlDeclaration = true,
        NewLineHandling = NewLineHandling.Entitize,
    };

    /// <param name="info">The values, already cleaned: see <see cref="PdfDocumentInfo.Cleaned"/>.</param>
    /// <param name="language">A BCP 47 tag, or null for none.</param>
    /// <param name="conformance">The standard the packet says the file conforms to.</param>
    /// <param name="facturX">The profile of the e-invoice the file carries, or null for none.</param>
    /// <exception cref="ArgumentException">A text has a character XML can't hold.</exception>
    public static byte[] Write(PdfDocumentInfo info, string? language, PdfConformance conformance, FacturXProfile? facturX)
    {
        ArgumentNullException.ThrowIfNull(info);

        using var stream = new MemoryStream();
        using (var xml = XmlWriter.Create(stream, Settings))
        {
            xml.WriteProcessingInstruction("xpacket", "begin=\"\uFEFF\" id=\"W5M0MpCehiHzreSzNTczkc9d\"");
            xml.WriteStartElement("x", "xmpmeta", "adobe:ns:meta/");
            xml.WriteStartElement("rdf", "RDF", RdfNamespace);
            WriteIdentification(xml, conformance);
            WriteDublinCore(xml, info, language);
            WritePdf(xml, info);
            WriteXmp(xml, info);
            if (facturX is not null)
            {
                FacturXMetadata.Write(xml, facturX);
            }

            xml.WriteEndElement();
            xml.WriteEndElement();
            xml.WriteProcessingInstruction("xpacket", "end=\"w\"");
        }

        return stream.ToArray();
    }

    private static void WriteIdentification(XmlWriter xml, PdfConformance conformance)
    {
        if (conformance == PdfConformance.None)
        {
            return;
        }

        WriteStartDescription(xml, "pdfaid", IdentificationNamespace);
        WriteText(xml, "pdfaid", "part", IdentificationNamespace, conformance == PdfConformance.PdfA2b ? "2" : "3");
        WriteText(xml, "pdfaid", "conformance", IdentificationNamespace, "B");
        xml.WriteEndElement();
    }

    private static void WriteDublinCore(XmlWriter xml, PdfDocumentInfo info, string? language)
    {
        if (info.Title is null && info.Subject is null && info.Author is null && language is null)
        {
            return;
        }

        WriteStartDescription(xml, "dc", DublinCoreNamespace);
        WriteOneItem(xml, "title", "Alt", info.Title);
        WriteOneItem(xml, "description", "Alt", info.Subject);
        WriteOneItem(xml, "creator", "Seq", info.Author);
        WriteOneItem(xml, "language", "Bag", language);
        xml.WriteEndElement();
    }

    private static void WritePdf(XmlWriter xml, PdfDocumentInfo info)
    {
        WriteStartDescription(xml, "pdf", PdfNamespace);
        WriteText(xml, "pdf", "Keywords", PdfNamespace, info.Keywords);
        WriteText(xml, "pdf", "Producer", PdfNamespace, PdfDocumentInfo.Producer);
        xml.WriteEndElement();
    }

    private static void WriteXmp(XmlWriter xml, PdfDocumentInfo info)
    {
        if (info.Creator is null && info.CreationDate is null)
        {
            return;
        }

        WriteStartDescription(xml, "xmp", XmpNamespace);
        WriteText(xml, "xmp", "CreatorTool", XmpNamespace, info.Creator);
        WriteText(xml, "xmp", "CreateDate", XmpNamespace, info.CreationDate is { } date ? FormatDate(date) : null);
        xml.WriteEndElement();
    }

    /// <summary>Opens an <c>rdf:Description</c> of the document for the properties of one namespace.</summary>
    internal static void WriteStartDescription(XmlWriter xml, string prefix, string namespaceUri)
    {
        xml.WriteStartElement("rdf", "Description", RdfNamespace);
        xml.WriteAttributeString("rdf", "about", RdfNamespace, string.Empty);
        xml.WriteAttributeString("xmlns", prefix, null, namespaceUri);
    }

    // A Dublin Core property: an RDF container with one item. An alternative's item is the text in the default language.
    private static void WriteOneItem(XmlWriter xml, string name, string container, string? text)
    {
        if (text is null)
        {
            return;
        }

        xml.WriteStartElement("dc", name, DublinCoreNamespace);
        xml.WriteStartElement("rdf", container, RdfNamespace);
        xml.WriteStartElement("rdf", "li", RdfNamespace);
        if (container == "Alt")
        {
            xml.WriteAttributeString("xml", "lang", null, "x-default");
        }

        xml.WriteString(text);
        xml.WriteEndElement();
        xml.WriteEndElement();
        xml.WriteEndElement();
    }

    private static void WriteText(XmlWriter xml, string prefix, string name, string namespaceUri, string? text)
    {
        if (text is not null)
        {
            xml.WriteElementString(prefix, name, namespaceUri, text);
        }
    }

    /// <summary>The same moment, offset and precision as <see cref="PdfDate.Format"/>, in the form of ISO 8601.</summary>
    private static string FormatDate(DateTimeOffset date) => date.ToString(
        date.Offset == TimeSpan.Zero ? "yyyy-MM-dd'T'HH:mm:ss'Z'" : "yyyy-MM-dd'T'HH:mm:sszzz",
        CultureInfo.InvariantCulture);
}
