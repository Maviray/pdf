using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.EInvoice;

// The e-invoice call through the public API (E-06): what it writes, when it throws, and that nothing it writes contradicts
// the XML. No validator is needed: EInvoiceValidatorTests asks them.
public sealed class EInvoiceTests
{
    private const string Level = InvoiceXmlSample.En16931;
    private const string ConformanceMessage =
        "An e-invoice is PDF/A-3b, and the document's conformance is PDF/A-2b. Leave it unset, or set PdfConformance.PdfA3b.";

    private static readonly DateTimeOffset Date = new(2026, 11, 24, 9, 0, 0, TimeSpan.FromHours(1));

    private static readonly byte[] Hello = "hello"u8.ToArray();

    private static readonly FontRegistry Fonts = new FontRegistry()
        .Register("Noto Sans", File.ReadAllBytes(TestFonts.NotoSansPath("Regular")));

    public static TheoryData<string, string> Relationships => new()
    {
        { InvoiceXmlSample.Minimum, "Data" },
        { InvoiceXmlSample.BasicWl, "Data" },
        { InvoiceXmlSample.Basic, "Alternative" },
        { InvoiceXmlSample.En16931, "Alternative" },
        { InvoiceXmlSample.Extended, "Alternative" },
    };

    [Theory]
    [MemberData(nameof(Relationships))]
    public void EachProfileIsWritten(string level, string relationship)
    {
        var path = GeneratedFiles.Save(Make(document => document.EInvoice(InvoiceXmlSample.Utf8(level))).ToBytes());
        var text = Latin1(File.ReadAllBytes(path));

        Assert.Contains("<pdfaid:part>3</pdfaid:part><pdfaid:conformance>B</pdfaid:conformance>", text, StringComparison.Ordinal);
        Assert.Equal(1, Regex.Count(text, "/OutputIntents \\["));
        Assert.Contains($"<fx:ConformanceLevel>{level}</fx:ConformanceLevel>", text, StringComparison.Ordinal);
        Assert.Contains("<fx:DocumentFileName>factur-x.xml</fx:DocumentFileName>", text, StringComparison.Ordinal);
        Assert.Contains(
            $"/F (factur-x.xml) /UF (factur-x.xml) /Desc (Factur-X invoice) /AFRelationship /{relationship} /EF",
            text,
            StringComparison.Ordinal);
        Assert.Contains("/Type /EmbeddedFile /Subtype /text#2Fxml /Params <</Size ", text, StringComparison.Ordinal);
        Assert.Contains("/ModDate (D:20261124090000+01'00')", text, StringComparison.Ordinal);
        var file = Assert.Single(EmbeddedFile.ReadAll(path));
        Assert.Equal("factur-x.xml", file.Name);
        Assert.Equal(InvoiceXmlSample.Utf8(level), file.Content);
    }

    // A file that names another profile than its XML passes veraPDF and Mustang, so this is the only check of it.
    [Theory]
    [InlineData("urn:factur-x.eu:1p0:minimum", "MINIMUM")]
    [InlineData("urn:factur-x.eu:1p0:basicwl", "BASIC WL")]
    [InlineData("urn:cen.eu:en16931:2017#compliant#urn:factur-x.eu:1p0:basic", "BASIC")]
    [InlineData("urn:cen.eu:en16931:2017", "EN 16931")]
    [InlineData("urn:cen.eu:en16931:2017#conformant#urn:factur-x.eu:1p0:extended", "EXTENDED")]
    public void TheMetadataNamesTheProfileOfTheXml(string guideline, string level)
    {
        var text = Latin1(Make(document => document.EInvoice(Encoding.UTF8.GetBytes(InvoiceXmlSample.Text(Level, guideline)))).ToBytes());

        Assert.Equal([level], Regex.Matches(text, "<fx:ConformanceLevel>(.*?)</fx:ConformanceLevel>").Select(match => match.Groups[1].Value));
        Assert.Equal([guideline], Regex.Matches(text, "<ram:GuidelineSpecifiedDocumentContextParameter><ram:ID>(.*?)</ram:ID>").Select(match => match.Groups[1].Value));
    }

    [Fact]
    public void TheXmlComesFirst()
    {
        var text = Latin1(Make(document => document
            .Attachment("z.txt", Hello)
            .EInvoice(InvoiceXmlSample.Utf8(Level))
            .Attachment("a.txt", Hello)).ToBytes());

        var names = Regex.Matches(text, @"/UF \((.*?)\)").Select(match => match.Groups[1].Value);
        Assert.Equal(["factur-x.xml", "z.txt", "a.txt"], names);
        var first = Regex.Match(text, @"(\d+) 0 obj\n<</Type /Filespec").Groups[1].Value;
        Assert.Contains($"/AF [{first} 0 R ", text, StringComparison.Ordinal);
        Assert.Contains($"(factur-x.xml) {first} 0 R", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(PdfConformance.None, false)]
    [InlineData(PdfConformance.None, true)]
    [InlineData(PdfConformance.PdfA3b, false)]
    [InlineData(PdfConformance.PdfA3b, true)]
    public void TheFileIsPdfA3b(PdfConformance? conformance, bool setAfter)
    {
        var text = Latin1(Make(document => WithConformance(document, conformance, setAfter)).ToBytes());

        Assert.Contains("<pdfaid:part>3</pdfaid:part>", text, StringComparison.Ordinal);
        Assert.Contains("<fx:ConformanceLevel>EN 16931<", text, StringComparison.Ordinal);
    }

    // Whichever call comes first, and whatever else PDF/A-2b or an e-invoice would refuse.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PdfA2bIsRefused(bool setAfter)
    {
        RefuseOnSave(ConformanceMessage, document => WithConformance(document, PdfConformance.PdfA2b, setAfter));
        RefuseOnSave(ConformanceMessage, document =>
        {
            WithConformance(document, PdfConformance.PdfA2b, setAfter);
            document.Metadata(metadata => metadata.Title(new string('a', 40000)));
            document.Attachment("a.txt", Hello);
            document.Page(page => page.Size(1, 1));
        });
        RefuseOnSave(ConformanceMessage, document => WithConformance(document, PdfConformance.PdfA2b, setAfter), withDate: false);
    }

    // An e-invoice without a date of its own takes the document's, which only a deterministic document may lack.
    [Fact]
    public void AnEInvoiceNeedsADate()
    {
        static Document Make(bool deterministic, bool created) => Document.Create(document =>
        {
            document.Settings(settings => settings.Deterministic(deterministic));
            document.Metadata(metadata => _ = created ? metadata.CreationDate(Date) : metadata);
            document.Attachment("a.txt", Hello, file => file.ModificationDate(Date));
            document.EInvoice(InvoiceXmlSample.Utf8(Level));
            document.Page(_ => { });
        });
        using var stream = new MemoryStream();

        var error = Assert.Throws<InvalidOperationException>(() => Make(deterministic: true, created: false).Save(stream));

        Assert.Equal("PDF/A-3b needs a date for the e-invoice. Set the metadata's CreationDate.", error.Message);
        Assert.Equal(0, stream.Length);
        Assert.NotEmpty(Make(deterministic: true, created: true).ToBytes());
        Assert.NotEmpty(Make(deterministic: false, created: false).ToBytes());
    }

    // What PDF/A refuses, an e-invoice refuses too, although no conformance was set.
    [Fact]
    public void AMissingCharacterThrows()
    {
        var document = Document.Create(builder =>
        {
            builder.Settings(settings => settings.Fonts(Fonts));
            builder.EInvoice(InvoiceXmlSample.Utf8(Level));
            builder.Page(page => page.Content().Text("中"));
        });

        Assert.Contains("PDF/A doesn't allow .notdef", Assert.Throws<LayoutException>(document.ToBytes).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void APageTooLargeForPdfAThrows() =>
        RefuseOnSave("Page set 1 is 14401 points wide, and PDF/A allows 3 to 14,400.", document =>
        {
            document.EInvoice(InvoiceXmlSample.Utf8(Level));
            document.Page(page => page.Size(14401, 100));
        });

    [Fact]
    public void ASecondEInvoiceThrows() => RefuseAtTheCall(
        "The document already has an e-invoice.",
        document => document.EInvoice(InvoiceXmlSample.Utf8(Level)),
        document => document.EInvoice(InvoiceXmlSample.Utf8(InvoiceXmlSample.Basic)));

    // Mustang looks for the invoice by all of these names, and takes the last one it finds.
    public static TheoryData<string> InvoiceNames =>
    [
        "factur-x.xml", "FACTUR-X.XML", "Factur-X.xml", "zugferd-invoice.xml", "ZUGFeRD-invoice.xml", "xrechnung.xml", "XRechnung.XML",
        "order-x.xml", "Order-X.xml",
    ];

    [Theory]
    [MemberData(nameof(InvoiceNames))]
    public void AnAttachmentOfAnInvoicesNameBeforeItThrows(string name) => RefuseAtTheCall(
        $"The document has an attachment named '{name}', and readers look for an e-invoice's XML by that name.",
        document => document.Attachment("a.txt", Hello).Attachment(name, Hello),
        document => document.EInvoice(InvoiceXmlSample.Utf8(Level)));

    [Theory]
    [MemberData(nameof(InvoiceNames))]
    public void AnAttachmentOfAnInvoicesNameAfterItThrows(string name)
    {
        var message = Taken(name);

        RefuseAtTheCall(message, document => document.EInvoice(InvoiceXmlSample.Utf8(Level)), document => document.Attachment(name, Hello));
        RefuseAtTheCall(message, document => document.EInvoice(InvoiceXmlSample.Utf8(Level)), document => document.Attachment(name, Hello, _ => { }));
    }

    [Theory]
    [MemberData(nameof(InvoiceNames))]
    public void AnAttachmentOfAnInvoicesNameWhoseCallbackAddsItThrows(string name) => RefuseAtTheCall(
        Taken(name),
        _ => { },
        document => document.Attachment(name, Hello, _ => document.EInvoice(InvoiceXmlSample.Utf8(Level))));

    [Theory]
    [InlineData("factur-x.pdf")]
    [InlineData("factur-x.xml.txt")]
    [InlineData("RE-1-xrechnung.xml")]
    [InlineData("order.xml")]
    [InlineData("invoice.xml")]
    public void OtherNamesAreFreeBesideAnEInvoice(string name)
    {
        var text = Latin1(Make(document => document.EInvoice(InvoiceXmlSample.Utf8(Level)).Attachment(name, Hello)).ToBytes());

        Assert.Contains($"/UF ({name})", text, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(InvoiceNames))]
    public void WithoutAnEInvoiceTheNamesAreFree(string name)
    {
        var text = Latin1(Make(document => document.Attachment(name, Hello)).ToBytes());

        Assert.Contains($"/UF ({name})", text, StringComparison.Ordinal);
        Assert.DoesNotContain("fx:", text, StringComparison.Ordinal);
        Assert.DoesNotContain("pdfaid", text, StringComparison.Ordinal);
    }

    [Fact]
    public void RefusedXmlThrowsAtTheCall()
    {
        var called = 0;

        var error = Assert.Throws<ArgumentException>(Make(document =>
        {
            called++;
            document.EInvoice("<a/>"u8.ToArray());
            called++;
        }).ToBytes);

        Assert.Equal("xml", error.ParamName);
        Assert.StartsWith("The XML isn't a Cross Industry Invoice:", error.Message, StringComparison.Ordinal);
        Assert.Equal(1, called);
    }

    [Fact]
    public void ANullXmlThrows() =>
        Assert.Equal("xml", Assert.Throws<ArgumentNullException>(Make(document => document.EInvoice(null!)).ToBytes).ParamName);

    [Fact]
    public void ACallThatFailedCanBeRepeated()
    {
        var text = Latin1(Make(document =>
        {
            Assert.Throws<ArgumentException>(() => document.EInvoice("<a/>"u8.ToArray()));
            Assert.Throws<ArgumentException>(() => document.EInvoice([]));
            document.EInvoice(InvoiceXmlSample.Utf8(Level));
        }).ToBytes());

        Assert.Equal(1, Regex.Count(text, "/Type /Filespec"));
    }

    // Without the failed call nothing of it stays: not the conformance, and not the name.
    [Fact]
    public void ACallThatFailedLeavesNothing()
    {
        var text = Latin1(Make(document =>
        {
            Assert.Throws<ArgumentException>(() => document.EInvoice("<a/>"u8.ToArray()));
            document.Attachment("factur-x.xml", Hello);
        }).ToBytes());

        Assert.DoesNotContain("pdfaid", text, StringComparison.Ordinal);
        Assert.DoesNotContain("fx:", text, StringComparison.Ordinal);
    }

    [Fact]
    public void TheBytesAreCopied()
    {
        var expected = InvoiceXmlSample.Utf8(Level);

        var path = GeneratedFiles.Save(Make(document =>
        {
            var buffer = InvoiceXmlSample.Utf8(Level);
            document.EInvoice(buffer);
            Array.Clear(buffer);
        }).ToBytes());

        Assert.Equal(expected, Assert.Single(EmbeddedFile.ReadAll(path)).Content);
    }

    // The forms real writers give their XML: what a library would tidy up must come out of the file as it went in.
    [Theory]
    [InlineData("\uFEFF", "", "")]
    [InlineData("", "\r\n  ", "")]
    [InlineData("", "\n\t", "\n")]
    [InlineData("", "", "\r\n")]
    [InlineData("", "", "\n\n")]
    [InlineData("", "", " \t ")]
    [InlineData("", "\r", "\r")]
    [InlineData("", "", "<!-- ä -->")]
    [InlineData("\uFEFF", "\r\n\t", "\r\n\r\n<?a b?>  \r\n")]
    public void TheXmlIsByteForByteTheCallers(string before, string between, string after)
    {
        foreach (var declaration in new[] { "", "<?xml version='1.0'  encoding=\"utf-8\"  ?>" + between })
        {
            var xml = Encoding.UTF8.GetBytes(before + declaration + InvoiceXmlSample.Text(Level).Replace("><", ">" + between + "<", StringComparison.Ordinal) + after);
            foreach (var level in new[] { CompressionLevel.NoCompression, CompressionLevel.Optimal })
            {
                var path = GeneratedFiles.Save(Make(document => document
                    .EInvoice(xml)
                    .Settings(settings => settings.Compression(level))).ToBytes());

                Assert.Equal(xml, Assert.Single(EmbeddedFile.ReadAll(path)).Content);
            }
        }
    }

    [Fact]
    public void SavesAreIdentical()
    {
        var document = Make(builder => builder.EInvoice(InvoiceXmlSample.Utf8(Level)).Attachment("ö.txt", Hello));
        var expected = document.ToBytes();
        Assert.Contains("<fx:ConformanceLevel>EN 16931<", Latin1(expected), StringComparison.Ordinal);
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("th-TH");
            Assert.Equal(expected, document.ToBytes());
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }

        var saves = new byte[16][];
        Parallel.For(0, saves.Length, i => saves[i] = document.ToBytes());
        Assert.All(saves, save => Assert.Equal(expected, save));
    }

    // A diagnostic's handler runs while the document is written, after everything was decided.
    [Fact]
    public void AnEInvoiceAddedWhileSavingIsntWritten()
    {
        var late = 0;

        var text = Latin1(Make(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).OnDiagnostic(_ =>
            {
                late++;
                document.EInvoice(InvoiceXmlSample.Utf8(Level));
            }));
            document.Page(page => page.Content().Text("Hallo").Bold());
        }).ToBytes());

        Assert.Equal(1, late);
        Assert.DoesNotContain("/Filespec", text, StringComparison.Ordinal);
        Assert.DoesNotContain("fx:", text, StringComparison.Ordinal);
        Assert.DoesNotContain("pdfaid", text, StringComparison.Ordinal);
    }

    [Fact]
    public void ADocumentWithoutAnEInvoiceHasNoneOfIt()
    {
        var text = Latin1(Make(_ => { }).ToBytes());

        Assert.DoesNotContain("factur-x", text, StringComparison.Ordinal);
        Assert.DoesNotContain("pdfaid", text, StringComparison.Ordinal);
    }

    private static void WithConformance(DocumentBuilder document, PdfConformance? conformance, bool setAfter)
    {
        void Set()
        {
            if (conformance is { } value)
            {
                document.Settings(settings => settings.Conformance(value));
            }
        }

        if (!setAfter)
        {
            Set();
        }

        document.EInvoice(InvoiceXmlSample.Utf8(Level));
        if (setAfter)
        {
            Set();
        }
    }

    private static void RefuseOnSave(string message, Action<DocumentBuilder> compose, bool withDate = true)
    {
        using var stream = new MemoryStream();

        var error = Assert.Throws<InvalidOperationException>(() => Make(compose, withDate).Save(stream));

        Assert.Equal(message, error.Message);
        Assert.Equal(0, stream.Length);
    }

    private static string Taken(string name) =>
        $"The document has an e-invoice, so no attachment can be named '{name}': readers look for an e-invoice's XML by that name.";

    private static void RefuseAtTheCall(string message, Action<DocumentBuilder> before, Action<DocumentBuilder> call)
    {
        var reached = false;

        var error = Assert.Throws<InvalidOperationException>(Make(document =>
        {
            before(document);
            reached = true;
            call(document);
            Assert.Fail("The call didn't throw.");
        }).ToBytes);

        Assert.True(reached, "An earlier call threw.");
        Assert.Equal(message, error.Message);
    }

    private static Document Make(Action<DocumentBuilder> compose, bool withDate = true) => Document.Create(document =>
    {
        document.Settings(settings => settings.Deterministic().Compression(CompressionLevel.NoCompression));
        document.Metadata(metadata => _ = withDate ? metadata.CreationDate(Date) : metadata);
        compose(document);
        document.Page(_ => { });
    });

    private static string Latin1(byte[] file) => Encoding.Latin1.GetString(file);
}
