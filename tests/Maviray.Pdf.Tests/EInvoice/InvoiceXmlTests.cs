using System.Diagnostics;
using System.Text;

namespace Maviray.Pdf.Tests.EInvoice;

// Reading the profile from an e-invoice's XML (E-06): which XML is read, which is refused, and with what message.
public sealed class InvoiceXmlTests
{
    private const string Rsm = "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100";
    private const string Ram = "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100";
    private const string En16931 = "urn:cen.eu:en16931:2017";
    private const string NoGuideline =
        "The XML names no guideline. A Factur-X invoice has one at ExchangedDocumentContext / GuidelineSpecifiedDocumentContextParameter / ID.";

    private const string TwoGuidelines = "The XML names more than one guideline.";

    public static TheoryData<string> Levels => [.. InvoiceXmlSample.Levels];

    [Theory]
    [MemberData(nameof(Levels))]
    public void EachProfileIsRead(string level)
    {
        var profile = InvoiceXml.ReadProfile(InvoiceXmlSample.Utf8(level));

        Assert.Equal((level, InvoiceXmlSample.Guideline(level)), (profile.ConformanceLevel, profile.Guideline));
    }

    [Theory]
    [InlineData("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'>CTX</rsm:X>")]
    [InlineData("<a:X xmlns:a='RSM' xmlns:b='RAM'><a:ExchangedDocumentContext><b:GuidelineSpecifiedDocumentContextParameter><b:ID>EN</b:ID></b:GuidelineSpecifiedDocumentContextParameter></a:ExchangedDocumentContext></a:X>")]
    [InlineData("<X xmlns='RSM'><ExchangedDocumentContext><GuidelineSpecifiedDocumentContextParameter xmlns='RAM'><ID>EN</ID></GuidelineSpecifiedDocumentContextParameter></ExchangedDocumentContext></X>")]
    [InlineData("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM' a='1'><rsm:ExchangedDocumentContext b='2'><ram:GuidelineSpecifiedDocumentContextParameter c='3'><ram:ID schemeID='x'>EN</ram:ID></ram:GuidelineSpecifiedDocumentContextParameter></rsm:ExchangedDocumentContext></rsm:X>")]
    [InlineData("<!-- a --><?b c?><rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'><!-- a --><rsm:ExchangedDocumentContext><?b?><ram:GuidelineSpecifiedDocumentContextParameter><!-- a --><ram:ID>EN</ram:ID><?b c?><!-- a --></ram:GuidelineSpecifiedDocumentContextParameter></rsm:ExchangedDocumentContext></rsm:X><!-- a --><?b?>\n")]
    [InlineData("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'><rsm:ExchangedDocumentContext><ram:GuidelineSpecifiedDocumentContextParameter><ram:ID><![CDATA[urn:cen.eu:en16931:2017]]></ram:ID></ram:GuidelineSpecifiedDocumentContextParameter></rsm:ExchangedDocumentContext></rsm:X>")]
    [InlineData("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'><rsm:ExchangedDocumentContext><ram:GuidelineSpecifiedDocumentContextParameter><ram:ID>urn&#58;cen.eu:en16931&#x3A;2017</ram:ID></ram:GuidelineSpecifiedDocumentContextParameter></rsm:ExchangedDocumentContext></rsm:X>")]
    [InlineData("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'>\n  <rsm:ExchangedDocumentContext>\n    <ram:TestIndicator/>\n    <ram:BusinessProcessSpecifiedDocumentContextParameter><ram:ID>A1</ram:ID></ram:BusinessProcessSpecifiedDocumentContextParameter>\n    <ram:GuidelineSpecifiedDocumentContextParameter>\n      <ram:ID>EN</ram:ID>\n    </ram:GuidelineSpecifiedDocumentContextParameter>\n  </rsm:ExchangedDocumentContext>\n  <rsm:ExchangedDocument><ram:ID>RE-1</ram:ID></rsm:ExchangedDocument>\n</rsm:X>\n")]
    [InlineData("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'><rsm:ExchangedDocument/>CTX</rsm:X>")]
    public void TheFormOfTheXmlDoesntMatter(string form) =>
        Assert.Equal("EN 16931", InvoiceXml.ReadProfile(Bytes(Expand(form))).ConformanceLevel);

    [Fact]
    public void XmlInUtf8IsRead()
    {
        var xml = Expand("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'>CTX<rsm:Ö>ö</rsm:Ö></rsm:X>");

        Read(Encoding.UTF8.GetBytes(xml));
        Read([.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(xml)]);
        foreach (var name in new[] { "UTF-8", "utf-8", "Utf-8" })
        {
            Read(Encoding.UTF8.GetBytes(Declared(name) + xml));
            Read([.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(Declared(name) + xml)]);
        }

        // A name that isn't ASCII in the first thing of the XML.
        Read(Encoding.UTF8.GetBytes(Expand("<ö:X xmlns:ö='RSM' xmlns:rsm='RSM' xmlns:ram='RAM'>CTX</ö:X>")));
        Read(Encoding.UTF8.GetBytes("<?ö ö?>" + xml));
        Read(Encoding.UTF8.GetBytes("<?xml version='1.0'?>" + xml));
        Read(Encoding.UTF8.GetBytes("<?xml version='1.0' standalone='yes'?>" + xml));
    }

    [Fact]
    public void XmlInAsciiAndLatin1IsRead()
    {
        Read(Encoding.ASCII.GetBytes(Declared("US-ASCII") + Invoice()));
        Read(Encoding.ASCII.GetBytes(Declared("us-ascii") + Invoice()));
        foreach (var name in new[] { "ISO-8859-1", "iso-8859-1" })
        {
            Read(Encoding.Latin1.GetBytes(Declared(name) + Expand("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'>CTX<a>ö</a></rsm:X>")));
        }
    }

    [Fact]
    public void XmlInAnotherEncodingIsRefused()
    {
        const string Utf16 = "The XML is in UTF-16. Write it in UTF-8, because not every reader of e-invoices reads other encodings.";
        const string Utf32 = "The XML is in UTF-32. Write it in UTF-8, because not every reader of e-invoices reads other encodings.";
        foreach (var encoding in new Encoding[] { Encoding.Unicode, Encoding.BigEndianUnicode })
        {
            foreach (var declaration in new[] { "", Declared("UTF-16"), "<?xml version='1.0'?>" })
            {
                Refuse([.. encoding.GetPreamble(), .. encoding.GetBytes(declaration + Invoice())], Utf16);
                Refuse(encoding.GetBytes(declaration + Invoice()), Utf16);
            }
        }

        foreach (var encoding in new Encoding[] { Encoding.UTF32, new UTF32Encoding(bigEndian: true, byteOrderMark: true) })
        {
            Refuse([.. encoding.GetPreamble(), .. encoding.GetBytes(Invoice())], Utf32);
            Refuse(encoding.GetBytes(Invoice()), Utf32);
        }
    }

    // UTF-16 says so in its declaration, or not at all, and .NET knows no windows-1252 unless the application registers it.
    [Theory]
    [InlineData("UTF-16")]
    [InlineData("UTF-32")]
    [InlineData("windows-1252")]
    [InlineData("x-unknown")]
    [InlineData("UTF-7")]
    [InlineData("ISO-8859-15")]
    [InlineData("utf8")]
    [InlineData("latin1")]
    public void ADeclarationOfAnotherEncodingIsRefused(string name)
    {
        var xml = Encoding.ASCII.GetBytes(Declared(name) + Invoice());

        Refuse(xml, AnotherEncoding(name));
        Refuse([.. Encoding.UTF8.Preamble, .. xml], AnotherEncoding(name));
    }

    // What an XmlSerializer with a StringWriter gives: it declares utf-16, whatever the text is written in then.
    [Fact]
    public void AStringWritersDeclarationIsNamed() => Refuse(
        Encoding.UTF8.GetBytes("<?xml version=\"1.0\" encoding=\"utf-16\"?>\r\n" + Expand("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'>CTX<a>ö</a></rsm:X>")),
        "The XML declares the encoding utf-16. Write it in UTF-8 and declare that, because not every reader of e-invoices reads other encodings.");

    // What .NET can read must not depend on what the application has registered. The registration can't be undone, and
    // no other test cares.
    [Theory]
    [InlineData("windows-1252")]
    [InlineData("ISO-8859-15")]
    [InlineData("macintosh")]
    [InlineData("koi8-r")]
    public void AnEncodingTheApplicationHasRegisteredIsRefused(string name)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        Refuse(Encoding.ASCII.GetBytes(Declared(name) + Invoice()), AnotherEncoding(name));
    }

    [Fact]
    public void BytesThatArentInTheEncodingAreRefused()
    {
        var utf8 = Encoding.ASCII.GetBytes(Invoice());
        byte[] invalid = [.. utf8[..^"</rsm:X>".Length], 0xC3, 0x28, .. utf8[^"</rsm:X>".Length..]];

        RefuseStarts(invalid, "The XML can't be read: ");

        // .NET would read the byte as a question mark.
        var ascii = Expand("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'>CTX<a>?</a></rsm:X>");
        foreach (var other in new byte[] { 0x80, 0x9F, 0xA0, 0xF5, 0xF6, 0xFF })
        {
            RefuseStarts(
                Encoding.Latin1.GetBytes(Declared("US-ASCII") + ascii.Replace('?', (char)other)),
                "The XML can't be read: It says that it is in US-ASCII, and holds other bytes.");
        }

        Read(Encoding.ASCII.GetBytes(Declared("US-ASCII") + ascii.Replace('?', (char)0x7F)));
    }

    // .NET reads a character that is cut at the end as if it weren't there.
    [Theory]
    [InlineData(new byte[] { 0xC3 })]
    [InlineData(new byte[] { 0xE2 })]
    [InlineData(new byte[] { 0xE2, 0x82 })]
    [InlineData(new byte[] { 0xF0 })]
    [InlineData(new byte[] { 0xF0, 0x9F })]
    [InlineData(new byte[] { 0xF0, 0x9F, 0x98 })]
    public void ACharacterCutAtTheEndIsRefused(byte[] tail)
    {
        foreach (var xml in new[] { Invoice(), Invoice() + "\n", Declared("UTF-8") + Invoice(), "<?xml version='1.0'?>" + Invoice() + "<!-- a -->" })
        {
            RefuseStarts([.. Encoding.ASCII.GetBytes(xml), .. tail], "The XML can't be read: ");
            RefuseStarts([.. Encoding.UTF8.Preamble, .. Encoding.ASCII.GetBytes(xml), .. tail], "The XML can't be read: ");
        }

        RefuseStarts([.. Encoding.ASCII.GetBytes(Declared("ISO-8859-1") + Invoice()), .. tail], "The XML can't be read: ");
    }

    // Characters XML can't have, as themselves and by their number.
    [Theory]
    [InlineData("&#0;")]
    [InlineData("&#1;")]
    [InlineData("&#x1F;")]
    [InlineData("&#xD800;")]
    [InlineData("&#xFFFE;")]
    [InlineData("&#x110000;")]
    [InlineData(1)]
    [InlineData(0x0B)]
    [InlineData(0x1F)]
    [InlineData(0xFFFE)]
    [InlineData(0xFFFF)]
    public void ACharacterXmlCantHaveIsRefused(object character)
    {
        var text = character is int code ? ((char)code).ToString() : (string)character;

        RefuseStarts(Bytes(Expand($"<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'>CTX<a>{text}</a></rsm:X>")), "The XML can't be read: ");
        RefuseStarts(Bytes(Expand($"<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'>CTX<a b='{text}'/></rsm:X>")), "The XML can't be read: ");
    }

    [Theory]
    [InlineData(" " + En16931)]
    [InlineData(En16931 + " ")]
    [InlineData(En16931 + "\n")]
    [InlineData("\t" + En16931)]
    [InlineData(En16931 + "&#13;")]
    [InlineData("urn:CEN.eu:en16931:2017")]
    [InlineData(En16931 + "#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0")]
    [InlineData(En16931 + "#conformant#urn.cpro.gouv.fr:1p0:extended-ctc-fr")]
    [InlineData("urn:ferd:CrossIndustryDocument:invoice:1p0:comfort")]
    [InlineData("urn:zugferd.de:2p0:basic")]
    [InlineData("")]
    [InlineData(" ")]
    public void TheGuidelineIsExact(string guideline)
    {
        var found = guideline.Replace("&#13;", "\r", StringComparison.Ordinal);

        Refuse(
            Bytes(Invoice(guideline)),
            $"The guideline '{found}' isn't one of Factur-X's profiles MINIMUM, BASIC WL, BASIC, EN 16931 and EXTENDED.");
    }

    [Theory]
    [InlineData("<Invoice xmlns='urn:oasis:names:specification:ubl:schema:xsd:Invoice-2'/>", "Invoice", "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2")]
    [InlineData("<r:CrossIndustryDocument xmlns:r='urn:ferd:CrossIndustryDocument:invoice:1p0'/>", "CrossIndustryDocument", "urn:ferd:CrossIndustryDocument:invoice:1p0")]
    [InlineData("<o:SCRDMCCBDACIOMessageStructure xmlns:o='urn:un:unece:uncefact:data:SCRDMCCBDACIOMessageStructure:100'/>", "SCRDMCCBDACIOMessageStructure", "urn:un:unece:uncefact:data:SCRDMCCBDACIOMessageStructure:100")]
    [InlineData("<CrossIndustryInvoice/>", "CrossIndustryInvoice", "")]
    [InlineData("<a:CrossIndustryInvoice xmlns:a='urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:200'/>", "CrossIndustryInvoice", "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:200")]
    [InlineData("<html/>", "html", "")]
    public void NotACrossIndustryInvoice(string xml, string root, string namespaceUri) => Refuse(
        Bytes(xml),
        $"The XML isn't a Cross Industry Invoice: its root is '{root}', in the namespace '{namespaceUri}'.");

    // The guideline must be where it belongs: the right elements, in the right namespaces, at the right depth.
    [Theory]
    [InlineData("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'/>")]
    [InlineData("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'><rsm:ExchangedDocumentContext/></rsm:X>")]
    [InlineData("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'><rsm:ExchangedDocumentContext><ram:GuidelineSpecifiedDocumentContextParameter/></rsm:ExchangedDocumentContext></rsm:X>")]
    [InlineData("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'><rsm:ExchangedDocumentContext><ram:ID>EN</ram:ID></rsm:ExchangedDocumentContext></rsm:X>")]
    [InlineData("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'><rsm:SupplyChainTradeTransaction>CTX</rsm:SupplyChainTradeTransaction></rsm:X>")]
    [InlineData("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'><rsm:ExchangedDocumentContext>CTX</rsm:ExchangedDocumentContext></rsm:X>")]
    [InlineData("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'><rsm:ExchangedDocumentContext><ram:GuidelineSpecifiedDocumentContextParameter><ram:Value><ram:ID>EN</ram:ID></ram:Value></ram:GuidelineSpecifiedDocumentContextParameter></rsm:ExchangedDocumentContext></rsm:X>")]
    [InlineData("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'><rsm:ExchangedDocumentContext><ram:BusinessProcessSpecifiedDocumentContextParameter><ram:ID>EN</ram:ID></ram:BusinessProcessSpecifiedDocumentContextParameter></rsm:ExchangedDocumentContext></rsm:X>")]
    [InlineData("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'><rsm:ExchangedDocumentContext><ram:GuidelineSpecifiedDocumentContextParameter ID='EN'/></rsm:ExchangedDocumentContext></rsm:X>")]
    [InlineData("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'><!-- CTX --></rsm:X>")]
    [InlineData("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'><![CDATA[CTX]]></rsm:X>")]
    [InlineData("<rsm:X xmlns:rsm='RSM' xmlns:ram='urn:other'>CTX</rsm:X>")]
    [InlineData("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'><ram:ExchangedDocumentContext><ram:GuidelineSpecifiedDocumentContextParameter><ram:ID>EN</ram:ID></ram:GuidelineSpecifiedDocumentContextParameter></ram:ExchangedDocumentContext></rsm:X>")]
    [InlineData("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'><rsm:ExchangedDocumentContext><rsm:GuidelineSpecifiedDocumentContextParameter><ram:ID>EN</ram:ID></rsm:GuidelineSpecifiedDocumentContextParameter></rsm:ExchangedDocumentContext></rsm:X>")]
    [InlineData("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'><rsm:ExchangedDocumentContext><ram:GuidelineSpecifiedDocumentContextParameter><rsm:ID>EN</rsm:ID></ram:GuidelineSpecifiedDocumentContextParameter></rsm:ExchangedDocumentContext></rsm:X>")]
    public void AGuidelineElsewhereDoesntCount(string form) => Refuse(Bytes(Expand(form)), NoGuideline);

    [Theory]
    [InlineData("<ram:GuidelineSpecifiedDocumentContextParameter><ram:ID>EN</ram:ID><ram:ID>EN</ram:ID></ram:GuidelineSpecifiedDocumentContextParameter>")]
    [InlineData("<ram:GuidelineSpecifiedDocumentContextParameter><ram:ID>EN</ram:ID></ram:GuidelineSpecifiedDocumentContextParameter><ram:GuidelineSpecifiedDocumentContextParameter><ram:ID>urn:factur-x.eu:1p0:minimum</ram:ID></ram:GuidelineSpecifiedDocumentContextParameter>")]
    [InlineData("<ram:GuidelineSpecifiedDocumentContextParameter><ram:ID/><ram:ID>EN</ram:ID></ram:GuidelineSpecifiedDocumentContextParameter>")]
    [InlineData("<ram:GuidelineSpecifiedDocumentContextParameter><ram:ID>EN</ram:ID><ram:ID/></ram:GuidelineSpecifiedDocumentContextParameter>")]
    public void TwoGuidelinesAreRefused(string context) =>
        Refuse(Bytes(Expand($"<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'><rsm:ExchangedDocumentContext>{context}</rsm:ExchangedDocumentContext></rsm:X>")), TwoGuidelines);

    [Fact]
    public void TwoContextsAreRefused() =>
        Refuse(Bytes(Expand("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'>CTXCTX</rsm:X>")), TwoGuidelines);

    [Theory]
    [InlineData("<ram:ID/>")]
    [InlineData("<ram:ID></ram:ID>")]
    [InlineData("<ram:ID><![CDATA[]]></ram:ID>")]
    public void AnEmptyIdIsRefused(string id) => Refuse(
        Bytes(Expand($"<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'><rsm:ExchangedDocumentContext><ram:GuidelineSpecifiedDocumentContextParameter>{id}</ram:GuidelineSpecifiedDocumentContextParameter></rsm:ExchangedDocumentContext></rsm:X>")),
        "The guideline '' isn't one of Factur-X's profiles MINIMUM, BASIC WL, BASIC, EN 16931 and EXTENDED.");

    // Readers don't agree on what such a guideline is: factur-x takes the first piece, and Mustang the last.
    [Theory]
    [InlineData("EN<!-- -->#conformant#urn:factur-x.eu:1p0:extended")]
    [InlineData("EN<?a b?>#conformant#urn:factur-x.eu:1p0:extended")]
    [InlineData("EN<![CDATA[#]]>conformant#urn:factur-x.eu:1p0:extended")]
    [InlineData("<!-- a -->EN")]
    [InlineData("EN<!-- a -->")]
    [InlineData("<!-- EN -->")]
    [InlineData("<?a b?>EN")]
    [InlineData("EN<?a b?>")]
    [InlineData("<![CDATA[urn:cen.eu]]>:en16931:2017")]
    [InlineData("urn:cen.eu<![CDATA[:en16931:2017]]>")]
    [InlineData("<![CDATA[EN]]><![CDATA[]]>")]
    [InlineData("<![CDATA[urn:cen.eu:]]><![CDATA[en16931:2017]]>")]
    [InlineData("\n<![CDATA[EN]]>")]
    [InlineData("<![CDATA[EN]]>\n")]
    [InlineData("<b/>EN")]
    [InlineData("EN<b/>")]
    [InlineData("urn:cen.eu:<b/>en16931:2017")]
    [InlineData("<b>EN</b>")]
    [InlineData("<ram:ID>EN</ram:ID>")]
    public void AGuidelineInPiecesIsRefused(string id) => Refuse(
        Bytes(Invoice(id.Replace("EN", En16931, StringComparison.Ordinal))),
        "The XML's guideline is in pieces. Write it as one text without a comment, a processing instruction or an element in it, because readers of e-invoices don't agree on what it is.");

    [Fact]
    public void TheWholeXmlMustBeWellFormed()
    {
        var xml = InvoiceXmlSample.Utf8(InvoiceXmlSample.Minimum);

        for (var length = 0; length < xml.Length; length++)
        {
            RefuseAny(xml[..length]);
        }

        foreach (var end in new[] { "x", "<a/>", "</a>", "<?xml version='1.0'?>", "&amp;", "<!--" })
        {
            RefuseStarts([.. xml, .. Encoding.UTF8.GetBytes(end)], "The XML can't be read: ");
        }

        RefuseStarts(Bytes(Expand("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'>CTX<b:a/></rsm:X>")), "The XML can't be read: ");

        // .NET takes the prefix of the declarations for an element's, and other readers don't.
        RefuseStarts(Bytes(Expand("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'>CTX<xmlns:a/></rsm:X>")), "The XML can't be read: ");
        RefuseStarts(Bytes(Expand("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'>CTX<a><xmlns:a>b</xmlns:a></a></rsm:X>")), "The XML can't be read: ");
        RefuseStarts(Bytes(" \n"), "The XML can't be read: ");
        RefuseStarts(Bytes(" " + Declared("UTF-8") + Invoice()), "The XML can't be read: ");
        RefuseStarts(Bytes("<?xml version='1.1'?>" + Invoice()), "The XML can't be read: ");
    }

    // .NET takes any version that starts with 1.0.
    [Theory]
    [InlineData("1.0x")]
    [InlineData("1.0 ")]
    [InlineData("1.00")]
    [InlineData("1.0.1")]
    [InlineData(" 1.0")]
    [InlineData("1")]
    [InlineData("2.0")]
    [InlineData("")]
    public void AnotherVersionIsRefused(string version) =>
        RefuseStarts(Bytes($"<?xml version='{version}' encoding='UTF-8'?>" + Invoice()), "The XML can't be read: ");

    [Fact]
    public void HostileXmlIsRefusedAtOnce()
    {
        var file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, En16931);
            var uri = new Uri(file).AbsoluteUri;
            foreach (var xml in new[]
            {
                "<!DOCTYPE a>" + Invoice(),
                $"<!DOCTYPE a [<!ENTITY g '{En16931}'>]>" + Invoice("&g;"),
                $"<!DOCTYPE a [<!ENTITY g SYSTEM '{uri}'>]>" + Invoice("&g;"),
                $"<!DOCTYPE a SYSTEM '{uri}'>" + Invoice(),
                "<!DOCTYPE a [<!ENTITY a0 'ha'>" + string.Concat(Enumerable.Range(1, 30).Select(i => $"<!ENTITY a{i} '&a{i - 1};&a{i - 1};'>")) + "]>" + Invoice("&a30;"),
                Invoice("&unknown;"),
            })
            {
                InTime(() => RefuseStarts(Bytes(xml), "The XML can't be read: "));
            }
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void LargeXmlIsReadInTime()
    {
        var deep = string.Concat(Enumerable.Repeat("<a>", 100_000)) + string.Concat(Enumerable.Repeat("</a>", 100_000));
        var wide = string.Concat(Enumerable.Repeat("<a b='c'/>", 200_000));
        var attributes = "<a " + string.Concat(Enumerable.Range(0, 20_000).Select(i => $"b{i}='' ")) + "/>";

        foreach (var content in new[] { deep, wide, attributes })
        {
            InTime(() => Read(Bytes(Expand($"<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'>CTX{content}</rsm:X>"))));
        }
    }

    // What the XML says goes into the message, but not all of a megabyte of it.
    [Fact]
    public void MessagesAreCut()
    {
        var text = new string('x', 1_000_000);

        InTime(() => Refuse(
            Bytes(Invoice(text)),
            $"The guideline '{new string('x', 200)}…' isn't one of Factur-X's profiles MINIMUM, BASIC WL, BASIC, EN 16931 and EXTENDED."));
        InTime(() => Refuse(
            Bytes($"<{text} xmlns='{text}'/>"),
            $"The XML isn't a Cross Industry Invoice: its root is '{new string('x', 200)}…', in the namespace '{new string('x', 200)}…'."));
        InTime(() => RefuseStarts(Bytes(Expand("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'>CTX") + $"<{text}></b>"), "The XML can't be read: "));
        InTime(() => Refuse(Encoding.ASCII.GetBytes(Declared(text) + Invoice()), AnotherEncoding(new string('x', 200) + "…")));
        Refuse(
            Bytes(Invoice(new string('x', 200))),
            $"The guideline '{new string('x', 200)}' isn't one of Factur-X's profiles MINIMUM, BASIC WL, BASIC, EN 16931 and EXTENDED.");
    }

    [Fact]
    public void ANullXmlThrows() =>
        Assert.Equal("xml", Assert.Throws<ArgumentNullException>(() => InvoiceXml.ReadProfile(null!)).ParamName);

    // X stands for the root, RSM and RAM for the namespaces, CTX for a context with EN 16931's guideline, and EN for it.
    private static string Expand(string form) => form
        .Replace("CTX", "<rsm:ExchangedDocumentContext><ram:GuidelineSpecifiedDocumentContextParameter><ram:ID>EN</ram:ID></ram:GuidelineSpecifiedDocumentContextParameter></rsm:ExchangedDocumentContext>", StringComparison.Ordinal)
        .Replace(":X", ":CrossIndustryInvoice", StringComparison.Ordinal)
        .Replace("<X", "<CrossIndustryInvoice", StringComparison.Ordinal)
        .Replace("</X", "</CrossIndustryInvoice", StringComparison.Ordinal)
        .Replace("'RSM'", $"'{Rsm}'", StringComparison.Ordinal)
        .Replace("'RAM'", $"'{Ram}'", StringComparison.Ordinal)
        .Replace(">EN<", $">{En16931}<", StringComparison.Ordinal)
        .Replace("'EN'", $"'{En16931}'", StringComparison.Ordinal);

    private static string Invoice(string guideline = En16931) => Expand("<rsm:X xmlns:rsm='RSM' xmlns:ram='RAM'>")
        + "<rsm:ExchangedDocumentContext><ram:GuidelineSpecifiedDocumentContextParameter><ram:ID>" + guideline
        + "</ram:ID></ram:GuidelineSpecifiedDocumentContextParameter></rsm:ExchangedDocumentContext></rsm:CrossIndustryInvoice>";

    private static string Declared(string encoding) => $"<?xml version='1.0' encoding='{encoding}'?>";

    private static string AnotherEncoding(string name) =>
        $"The XML declares the encoding {name}. Write it in UTF-8 and declare that, because not every reader of e-invoices reads other encodings.";

    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

    private static void Read(byte[] xml) => Assert.Equal("EN 16931", InvoiceXml.ReadProfile(xml).ConformanceLevel);

    private static void Refuse(byte[] xml, string message)
    {
        var error = RefuseAny(xml);
        Assert.Equal(message + " (Parameter 'xml')", error.Message);
    }

    private static void RefuseStarts(byte[] xml, string start) => Assert.StartsWith(start, RefuseAny(xml).Message, StringComparison.Ordinal);

    private static ArgumentException RefuseAny(byte[] xml)
    {
        var error = Assert.Throws<ArgumentException>(() => InvoiceXml.ReadProfile(xml));
        Assert.Equal("xml", error.ParamName);
        Assert.True(error.Message.Length < 1000, error.Message);
        Assert.Null(error.InnerException); // It would hold all of what the XML says, and loggers write it out.
        return error;
    }

    private static void InTime(Action action)
    {
        var watch = Stopwatch.StartNew();
        action();
        Assert.True(watch.ElapsedMilliseconds < 2000, $"It took {watch.ElapsedMilliseconds} ms.");
    }
}
