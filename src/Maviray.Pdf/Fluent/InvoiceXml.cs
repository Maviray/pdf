using System.Text.Unicode;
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
    private const string Latin1 = "iso-8859-1";
    private const string Pieces =
        "The XML's guideline is in pieces. Write it as one text without a comment, a processing instruction or an element in it, because readers of e-invoices don't agree on what it is.";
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
    private static readonly string[] Encodings = ["utf-8", Ascii, Latin1];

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
            throw new ArgumentException(
                $"The XML is in {wide}. Write it in UTF-8, because not every reader of e-invoices reads other encodings.",
                nameof(xml));
        }

        List<string> guidelines;
        try
        {
            var encoding = DeclaredEncoding(xml);
            CheckEncoding(encoding, xml);
            guidelines = ReadGuidelines(xml);

            // .NET drops a character that is cut at the end.
            if (!string.Equals(encoding, Latin1, StringComparison.OrdinalIgnoreCase) && !Utf8.IsValid(xml))
            {
                throw new XmlException("It holds bytes that aren't UTF-8.");
            }
        }
        catch (XmlException error)
        {
            // Without the exception itself, whose message can be as long as the XML.
            throw new ArgumentException($"The XML can't be read: {Quoted(error.Message)}", nameof(xml));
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

        // The guideline that is open, or null when nothing of it has been read.
        string? text = null;

        // How many elements of the path are open, one inside the other from the root.
        var matched = 0;
        while (reader.Read())
        {
            switch (reader.NodeType)
            {
                case XmlNodeType.Element when reader.Prefix == "xmlns":
                    // .NET allows it, and other readers don't.
                    throw new XmlException($"The element '{reader.Name}' has the prefix 'xmlns'.");
                case XmlNodeType.Element when reader.Depth == 0 && !IsOnPath(reader, 0):
                    throw new ArgumentException(
                        $"The XML isn't a Cross Industry Invoice: its root is '{Quoted(reader.LocalName)}', in the namespace '{Quoted(reader.NamespaceURI)}'.",
                        nameof(xml));
                case XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace
                    when matched == Path.Length && text is null:
                    text = reader.Value;
                    break;
                case not XmlNodeType.EndElement when matched == Path.Length:
                    // Whatever the pieces are together: factur-x takes the first of them for the guideline, and Mustang the last.
                    throw new ArgumentException(Pieces, nameof(xml));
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
                case XmlNodeType.EndElement when reader.Depth < matched:
                    if (matched == Path.Length)
                    {
                        guidelines.Add(text ?? string.Empty);
                        text = null;
                    }

                    matched = reader.Depth;
                    break;
            }
        }

        return guidelines;
    }

    private static bool IsOnPath(XmlReader reader, int depth) =>
        depth < Path.Length && reader.LocalName == Path[depth].Name && reader.NamespaceURI == Path[depth].Namespace;

    /// <summary>
    /// The encoding the XML declares, or null. It is read from text, because from bytes .NET switches to that encoding at
    /// once, and throws when the bytes aren't in it.
    /// </summary>
    private static string? DeclaredEncoding(byte[] xml)
    {
        using var reader = XmlReader.Create(new StreamReader(new MemoryStream(xml)), Settings);
        reader.Read();
        if (reader.NodeType != XmlNodeType.XmlDeclaration)
        {
            return null;
        }

        // .NET takes any version that starts with 1.0, and other readers don't.
        var version = reader.GetAttribute("version");
        return version == "1.0"
            ? reader.GetAttribute("encoding")
            : throw new XmlException($"Its version is '{version}', and not '1.0'.");
    }

    private static void CheckEncoding(string? name, byte[] xml)
    {
        if (name is null)
        {
            return;
        }

        if (!Encodings.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            throw new ArgumentException(
                $"The XML declares the encoding {Quoted(name)}. Write it in UTF-8 and declare that, because not every reader of e-invoices reads other encodings.",
                nameof(xml));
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

    // What the XML says, in a message that stays readable whatever it says.
    private static string Quoted(string text) => text.Length <= MaxQuotedLength ? text : text[..MaxQuotedLength] + "…";
}
