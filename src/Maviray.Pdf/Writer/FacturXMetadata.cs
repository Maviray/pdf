using System.Xml;

namespace Maviray.Pdf.Writer;

/// <summary>
/// The part of the XMP packet that makes a PDF a Factur-X / ZUGFeRD invoice (spec E-06): the four properties that name the
/// attached XML and its profile, and the PDF/A extension schema that describes them, without which PDF/A forbids them.
/// </summary>
internal static class FacturXMetadata
{
    private const string FacturXNamespace = "urn:factur-x:pdfa:CrossIndustryDocument:invoice:1p0#";
    private const string ExtensionNamespace = "http://www.aiim.org/pdfa/ns/extension/";
    private const string SchemaNamespace = "http://www.aiim.org/pdfa/ns/schema#";
    private const string PropertyNamespace = "http://www.aiim.org/pdfa/ns/property#";

    // The properties in the order of the schema, and what it says each one is.
    private static readonly (string Name, string Description)[] Properties =
    [
        ("DocumentFileName", "The name of the embedded XML document"),
        ("DocumentType", "The type of the hybrid document"),
        ("Version", "The version of the standard"),
        ("ConformanceLevel", "The conformance level"),
    ];

    /// <summary>Writes both, inside the packet's <c>rdf:RDF</c>.</summary>
    public static void Write(XmlWriter xml, FacturXProfile profile)
    {
        ArgumentNullException.ThrowIfNull(xml);
        ArgumentNullException.ThrowIfNull(profile);

        XmpPacket.WriteStartDescription(xml, "fx", FacturXNamespace);
        xml.WriteElementString("fx", "DocumentType", FacturXNamespace, "INVOICE");
        xml.WriteElementString("fx", "DocumentFileName", FacturXNamespace, FacturXProfile.FileName);
        xml.WriteElementString("fx", "Version", FacturXNamespace, "1.0");
        xml.WriteElementString("fx", "ConformanceLevel", FacturXNamespace, profile.ConformanceLevel);
        xml.WriteEndElement();
        WriteSchema(xml);
    }

    private static void WriteSchema(XmlWriter xml)
    {
        XmpPacket.WriteStartDescription(xml, "pdfaExtension", ExtensionNamespace);
        xml.WriteAttributeString("xmlns", "pdfaSchema", null, SchemaNamespace);
        xml.WriteAttributeString("xmlns", "pdfaProperty", null, PropertyNamespace);
        xml.WriteStartElement("pdfaExtension", "schemas", ExtensionNamespace);
        xml.WriteStartElement("rdf", "Bag", XmpPacket.RdfNamespace);
        WriteStartResource(xml);
        xml.WriteElementString("pdfaSchema", "schema", SchemaNamespace, "Factur-X PDFA Extension Schema");
        xml.WriteElementString("pdfaSchema", "namespaceURI", SchemaNamespace, FacturXNamespace);
        xml.WriteElementString("pdfaSchema", "prefix", SchemaNamespace, "fx");
        xml.WriteStartElement("pdfaSchema", "property", SchemaNamespace);
        xml.WriteStartElement("rdf", "Seq", XmpPacket.RdfNamespace);
        foreach (var (name, description) in Properties)
        {
            WriteStartResource(xml);
            xml.WriteElementString("pdfaProperty", "name", PropertyNamespace, name);
            xml.WriteElementString("pdfaProperty", "valueType", PropertyNamespace, "Text");
            xml.WriteElementString("pdfaProperty", "category", PropertyNamespace, "external");
            xml.WriteElementString("pdfaProperty", "description", PropertyNamespace, description);
            xml.WriteEndElement();
        }

        xml.WriteEndElement(); // rdf:Seq
        xml.WriteEndElement(); // pdfaSchema:property
        xml.WriteEndElement(); // rdf:li
        xml.WriteEndElement(); // rdf:Bag
        xml.WriteEndElement(); // pdfaExtension:schemas
        xml.WriteEndElement(); // rdf:Description
    }

    // An item whose elements are the fields of one structure.
    private static void WriteStartResource(XmlWriter xml)
    {
        xml.WriteStartElement("rdf", "li", XmpPacket.RdfNamespace);
        xml.WriteAttributeString("rdf", "parseType", XmpPacket.RdfNamespace, "Resource");
    }
}
