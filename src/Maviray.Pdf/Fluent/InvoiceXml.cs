using System.Text;
using System.Xml;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf;

/// <summary>
/// Reads the profile from an e-invoice's XML (spec E-06): the guideline at CrossIndustryInvoice / ExchangedDocumentContext /
/// GuidelineSpecifiedDocumentContextParameter / ID. The whole XML is read, so XML that is cut short is refused, and nothing
/// else of it is checked. It comes from the caller and may be hostile, so DTDs are prohibited and nothing is resolved.
/// </summary>
internal static class InvoiceXml
{
    private const string RootNamespace = "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100";
    private const string AggregateNamespace = "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100";
    private const string Ascii = "us-ascii";
    private const int MaxQuotedLength = 200;

    // The way to the guideline: an element for each depth.
    private static readonly (string Name, string Namespace)[] Path =
    [
        ("CrossIndustryInvoice", RootNamespace),
        ("ExchangedDocumentContext", RootNamespace),
        ("GuidelineSpecifiedDocumentContextParameter", AggregateNamespace),
        ("ID", AggregateNamespace),
    ];

    // ASCII, and the two encodings every reader of XML knows besides. .NET would read others, and more of them when the
    // application has registered them.
    private static readonly string[] Encodings = ["utf-8", Ascii, "iso-8859-1"];

    private static readonly XmlReaderSettings Settings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
    };

    /// <exception cref="ArgumentNullException"><paramref name="xml"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="xml"/> isn't the XML of an invoice in one of the profiles.</exception>
    public static FacturXProfile ReadProfile(byte[] xml)
    {
        ArgumentNullException.ThrowIfNull(xml);
        if (WideEncoding(xml) is { } wide)
        {
            throw new ArgumentException(UnsupportedEncoding(wide), nameof(xml));
        }

        List<string> guidelines;
        try
        {
            guidelines = ReadGuidelines(xml);
        }
        catch (XmlException error)
        {
            throw new ArgumentException($"The XML can't be read: {Quoted(error.Message)}", nameof(xml), error);
        }

        if (guidelines.Count != 1)
        {
            throw new ArgumentException(
                guidelines.Count > 1
                    ? "The XML names more than one guideline."
                    : "The XML names no guideline. A Factur-X invoice has one at ExchangedDocumentContext / GuidelineSpecifiedDocumentContextParameter / ID.",
                nameof(xml));
        }

        return FacturXProfile.Find(guidelines[0]) ?? throw new ArgumentException(
            $"The guideline '{Quoted(guidelines[0])}' isn't one of Factur-X's profiles MINIMUM, BASIC WL, BASIC, EN 16931 and EXTENDED.",
            nameof(xml));
    }

    /// <summary>The text of every guideline at its place, read to the end of the XML.</summary>
    private static List<string> ReadGuidelines(byte[] xml)
    {
        using var reader = XmlReader.Create(new MemoryStream(xml), Settings);
        var guidelines = new List<string>();

        // Of every guideline together, which only matters when there is one.
        var text = new StringBuilder();

        // How many elements of the path are open, one inside the other from the root.
        var matched = 0;
        while (reader.Read())
        {
            switch (reader.NodeType)
            {
                case XmlNodeType.XmlDeclaration:
                    CheckVersion(reader.GetAttribute("version"));
                    CheckEncoding(reader.GetAttribute("encoding"), xml);
                    break;
                case XmlNodeType.Element when reader.Depth == 0 && !IsOnPath(reader, 0):
                    throw new ArgumentException(
                        $"The XML isn't a Cross Industry Invoice: its root is '{Quoted(reader.LocalName)}', in the namespace '{Quoted(reader.NamespaceURI)}'.",
                        nameof(xml));
                case XmlNodeType.Element when matched == Path.Length:
                    // An element inside the identifier: whatever text is around it, no reader takes it for a profile's.
                    text.Append('<').Append(reader.LocalName).Append('>');
                    break;
                case XmlNodeType.Element when reader.Depth == matched && IsOnPath(reader, matched):
                    if (!reader.IsEmptyElement)
                    {
                        matched++;
                    }
                    else if (matched == Path.Length - 1)
                    {
                        guidelines.Add(string.Empty);
                    }

                    break;
                case XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace
                    when matched == Path.Length && reader.Depth == matched:
                    text.Append(reader.Value);
                    break;
                case XmlNodeType.EndElement when reader.Depth < matched:
                    if (matched == Path.Length)
                    {
                        guidelines.Add(text.ToString());
                    }

                    matched = reader.Depth;
                    break;
            }
        }

        return guidelines;
    }

    private static bool IsOnPath(XmlReader reader, int depth) =>
        depth < Path.Length && reader.LocalName == Path[depth].Name && reader.NamespaceURI == Path[depth].Namespace;

    // .NET takes any version that starts with 1.0, and other readers don't.
    private static void CheckVersion(string? version)
    {
        if (version != "1.0")
        {
            throw new XmlException($"Its version is '{version}', and not '1.0'.");
        }
    }

    private static void CheckEncoding(string? name, byte[] xml)
    {
        if (name is null)
        {
            return;
        }

        if (!Encodings.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            throw new ArgumentException(UnsupportedEncoding(name), nameof(xml));
        }

        // .NET reads a byte that isn't ASCII as a question mark.
        if (string.Equals(name, Ascii, StringComparison.OrdinalIgnoreCase) && xml.AsSpan().ContainsAnyExceptInRange((byte)0, (byte)0x7F))
        {
            throw new XmlException("It says that it is in US-ASCII, and holds other bytes.");
        }
    }

    /// <summary>UTF-16 or UTF-32, from a byte-order mark or from the NULs around the first characters, or null.</summary>
    private static string? WideEncoding(ReadOnlySpan<byte> xml)
    {
        if (xml.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE, 0, 0]) || xml.StartsWith((ReadOnlySpan<byte>)[0, 0, 0xFE, 0xFF]))
        {
            return "UTF-32";
        }

        if (xml.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]) || xml.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF]))
        {
            return "UTF-16";
        }

        return xml[..Math.Min(4, xml.Length)].Count((byte)0) switch
        {
            0 => null,
            3 => "UTF-32",
            _ => "UTF-16",
        };
    }

    private static string UnsupportedEncoding(string name) =>
        $"The XML is in {Quoted(name)}. Write it in UTF-8, because not every reader of e-invoices reads other encodings.";

    // What the XML says, in a message that stays readable whatever it says.
    private static string Quoted(string text) => text.Length <= MaxQuotedLength ? text : text[..MaxQuotedLength] + "…";
}
