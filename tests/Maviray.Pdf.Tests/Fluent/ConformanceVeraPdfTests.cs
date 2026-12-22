using System.Buffers.Binary;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Text;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Validation;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Fluent;

// What a conforming document may hold, checked with veraPDF (E-09): ordinary content, and the unusual content that comes
// closest to what PDF/A forbids. ConformanceTests checks what is refused.
public sealed class ConformanceVeraPdfTests
{
    private static readonly FontRegistry Fonts = new FontRegistry()
        .Register("Noto Sans", File.ReadAllBytes(TestFonts.NotoSansPath("Regular")))
        .Register("Noto Sans", File.ReadAllBytes(TestFonts.NotoSansPath("Bold")))
        .Register("Noto Sans", File.ReadAllBytes(TestFonts.NotoSansPath("Italic")));

    private static readonly DateTimeOffset Date = new(2026, 11, 24, 9, 0, 0, TimeSpan.FromHours(1));

    private static readonly byte[] EveryByte =
        [.. Enumerable.Range(0, 256).Select(value => (byte)value), .. "\r\nendstream\nendobj\n%%EOF\r"u8];

    [Theory]
    [InlineData(PdfConformance.PdfA2b, "2b")]
    [InlineData(PdfConformance.PdfA3b, "3b")]
    public void ADocumentPasses(PdfConformance conformance, string flavour) => Check(
        Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Conformance(conformance));
            document.Metadata(metadata => metadata.Title("Fatura – Счёт № 42").Author("Ayşe Yılmaz").Language("tr-TR"));
            document.Page(page =>
            {
                page.Margin(2, Unit.Centimetre);
                page.Background(Color.FromHex("#f4f4ff"));
                page.Header().BorderBottom(1, Color.Black).Text("Maviray GmbH").Bold();
                page.Content().Column(column =>
                {
                    column.Item().Text("Yağız İğdır, Наталья Ковалёва").Italic();

                    // Ligatures, so the ToUnicode maps a CID to several letters (RG-02; the P3.5 review's Important 2).
                    column.Item().Text("Hoffmann Beschaffung: offizielle Pflege");
                    column.Item().Text(text =>
                    {
                        text.Span("unterstrichen").Underline();
                        text.Span(" und durchgestrichen").Strikethrough().FontColor(Color.FromRgb(200, 0, 0));
                    });
                    column.Item().HorizontalLine(0.5, Color.Black);
                    column.Item().Background(Color.FromRgb(255, 240, 200)).Padding(6).Row(row =>
                    {
                        row.Fixed(80).Text("Menge");
                        row.Flex().AlignRight().Text("1.234,50 €");
                    });
                    column.Item().PageBreak();
                    column.Item().Text("Zweite Seite");
                });
                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span("Seite ");
                    text.PageNumber();
                    text.Span(" von ");
                    text.PageCount();
                });
            });
            document.Page(page =>
            {
                page.Size(PageSize.A5.Landscape());
                page.Content().Text("Anhang");
            });
        }),
        flavour);

    // Link annotations, a named destination and, in 3b, the destinations' tree beside the attachments' (P3 navigation
    // spec, LK-04).
    [Theory]
    [InlineData(PdfConformance.PdfA2b, "2b")]
    [InlineData(PdfConformance.PdfA3b, "3b")]
    public void ADocumentWithLinksPasses(PdfConformance conformance, string flavour) => Check(
        Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Conformance(conformance));
            document.Metadata(metadata => metadata.Title("Links").Language("de-DE"));
            if (conformance == PdfConformance.PdfA3b)
            {
                document.Attachment("notes.txt", Encoding.ASCII.GetBytes("notes"));
            }

            document.Page(page => page.Content().Column(column =>
            {
                column.Item().Link("terms").Text("Siehe die Zahlungsbedingungen.");
                column.Item().Hyperlink("https://bücher.example/straße").Text("bücher.example");
                column.Item().PageBreak();
                column.Item().Section("terms").Text("Zahlungsbedingungen");
            }));
        }),
        flavour);

    // An outline of three levels, a title beyond ASCII and a heading chained with a section (P3 navigation spec, BK-02).
    [Theory]
    [InlineData(PdfConformance.PdfA2b, "2b")]
    [InlineData(PdfConformance.PdfA3b, "3b")]
    public void ADocumentWithBookmarksPasses(PdfConformance conformance, string flavour) => Check(
        Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Conformance(conformance));
            document.Metadata(metadata => metadata.Title("Bookmarks").Language("de-DE"));
            document.Page(page => page.Content().Column(column =>
            {
                column.Item().Heading("Rechnung").Text("Rechnung");
                column.Item().Heading("Positionen", 2).Text("Positionen");
                column.Item().Heading("Счёт № 42", 3).Text("Счёт № 42");
                column.Item().Section("terms").Heading("Zahlungsbedingungen", 2).Text("Zahlungsbedingungen");
            }));
        }),
        flavour);

    // Roman front matter, then a decimal body with its count: /PageLabels in the catalog (spec PN-03).
    [Theory]
    [InlineData(PdfConformance.PdfA2b, "2b")]
    [InlineData(PdfConformance.PdfA3b, "3b")]
    public void ADocumentWithPageNumbersPasses(PdfConformance conformance, string flavour) => Check(
        Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Conformance(conformance));
            document.Page(page =>
            {
                page.PageNumbers(NumberFormat.LowerRoman);
                page.Content().Text("Vorwort");
                page.Footer().Text(text => text.PageNumber());
            });
            document.Page(page =>
            {
                page.PageNumbers(NumberFormat.Decimal);
                page.Content().Text("Rechnung");
                page.Footer().Text(text =>
                {
                    text.PageNumber();
                    text.Span(" von ");
                    text.PageCount();
                });
            });
        }),
        flavour);

    // A contents page of three levels, a heading chained with a section, and a linked PageNumberOf (spec TC-01, LK-04).
    [Theory]
    [InlineData(PdfConformance.PdfA2b, "2b")]
    [InlineData(PdfConformance.PdfA3b, "3b")]
    public void ADocumentWithContentsPasses(PdfConformance conformance, string flavour) => Check(
        Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Conformance(conformance));
            document.Metadata(metadata => metadata.Title("Contents").Language("de-DE"));
            document.Page(page => page.Content().Column(column =>
            {
                column.Item().TableOfContents();
                column.Item().Text(text =>
                {
                    text.Span("Siehe Seite ");
                    text.PageNumberOf("terms").Link("terms");
                });
                column.Item().PageBreak();
                column.Item().Heading("Rechnung").Text("Rechnung");
                column.Item().Heading("Positionen", 2).Text("Positionen");
                column.Item().Heading("Summen", 3).Text("Summen");
                column.Item().PageBreak();
                column.Item().Section("terms").Heading("Zahlungsbedingungen", 2).Text("Zahlungsbedingungen");
            }));
        }),
        flavour);

    // Superscripts, subscripts, a background, and every line style as an underline and as a strikethrough, each in a
    // colour other than the text's (spec SP-01 to SP-03).
    [Theory]
    [InlineData(PdfConformance.PdfA2b, "2b")]
    [InlineData(PdfConformance.PdfA3b, "3b")]
    public void ADocumentWithSpanFeaturesPasses(PdfConformance conformance, string flavour) => Check(
        Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Conformance(conformance));
            document.Metadata(metadata => metadata.Title("Span features").Language("de-DE"));
            document.Page(page => page.Content().Text(text =>
            {
                text.Span("H");
                text.Span("2").Subscript();
                text.Span("O und m");
                text.Span("2").Superscript();
                text.Span(" mit Hinterlegung").BackgroundColor(Color.FromHex("#FFF2CC"));
                foreach (var style in Enum.GetValues<TextLineStyle>())
                {
                    text.Span($" {style}").Underline(style, Color.FromHex("#C00000"));
                    text.Span($" {style}").Strikethrough(style, Color.FromHex("#1F4E79"));
                }
            }));
        }),
        flavour);

    // A justified text of three paragraphs, with spacing and a first-line indent, one holding a line separator, and a
    // text cut to two lines, ending in an ellipsis (spec PA-01, PA-02).
    [Theory]
    [InlineData(PdfConformance.PdfA2b, "2b")]
    [InlineData(PdfConformance.PdfA3b, "3b")]
    public void ADocumentWithParagraphFeaturesPasses(PdfConformance conformance, string flavour) => Check(
        Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Conformance(conformance));
            document.Metadata(metadata => metadata.Title("Paragraph features").Language("de-DE"));
            document.Page(page => page.Content().Column(column =>
            {
                column.Item().Text(text => text.Justify().ParagraphSpacing(6).FirstLineIndent(12).Span(
                    "Der erste Absatz ist lang genug, um auf dieser Seite mehr als eine Zeile zu f\u00FCllen, und er endet hier.\n"
                    + "Der zweite Absatz bricht eine Zeile\u2028mit einem Zeilentrenner und geht im selben Absatz weiter.\n"
                    + "Der dritte Absatz schlie\u00DFt den Text ab, nach dem Abstand, den die beiden ersten haben."));
                column.Item().Width(120).Text(text => text.MaxLines(2).Span(
                    "Dieser Text ist zu lang f\u00FCr zwei Zeilen dieser Breite, also endet seine zweite Zeile mit Auslassungspunkten."));
            }));
        }),
        flavour);

    // A justified text over several lines, with an image at its first line's start, a framed text in its middle and an
    // image hung from its line's top (spec IE-01).
    [Theory]
    [InlineData(PdfConformance.PdfA2b, "2b")]
    [InlineData(PdfConformance.PdfA3b, "3b")]
    public void ADocumentWithInlineElementsPasses(PdfConformance conformance, string flavour) => Check(
        Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Conformance(conformance));
            document.Metadata(metadata => metadata.Title("Inline elements").Language("en-GB"));
            document.Page(page => page.Content().Width(200).Text(text =>
            {
                text.Justify();
                text.Inline().Width(12).Height(12).Image(TestImages.Bytes("rgb.jpg"), ImageFit.Stretch);
                text.Span(" This text starts with an image and goes on over several lines, so that it is justified, with ");
                text.Inline(InlineAlignment.Middle).Border(1, Color.Black).Text("a framed note");
                text.Span(" in the text's middle and an image hung from its line's top ");
                text.Inline(InlineAlignment.Top).Width(24).Height(16).Image(TestImages.Bytes("rgb.jpg"), ImageFit.Stretch);
                text.Span(" before the text ends on its last line.");
            }));
        }),
        flavour);

    // Grey and RGB JPEGs, the RGB one held as such and the other turned by Exif (spec IM-08).
    [Theory]
    [InlineData(PdfConformance.PdfA2b, "2b")]
    [InlineData(PdfConformance.PdfA3b, "3b")]
    public void GreyAndRgbJpegsPass(PdfConformance conformance, string flavour) => Check(
        Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Conformance(conformance));
            document.Page(page => page.Content().Column(column =>
            {
                foreach (var name in new[] { "grey.jpg", "rgb.jpg", "rgb-ids.jpg", "orientation-6.jpg", "progressive.jpg" })
                {
                    column.Item().Width(48).Image(TestImages.Bytes(name));
                }
            }));
        }),
        flavour);

    // A CMYK JPEG with a press profile of its own, whose colours needn't match the sRGB output intent (spec IC-04).
    [Theory]
    [InlineData(PdfConformance.PdfA2b, "2b")]
    [InlineData(PdfConformance.PdfA3b, "3b")]
    public void ACmykJpegWithAProfileIsAccepted(PdfConformance conformance, string flavour) => Check(
        Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Conformance(conformance));
            document.Page(page => page.Content().Width(96).Image(ProfiledImages.Jpeg(TestImages.Bytes("cmyk-adobe.jpg"), TestProfiles.Cmyk)));
        }),
        flavour);

    // Grey and RGB JPEGs, and a palette PNG and a transparent one, each with a profile of its own (IC-03).
    [Fact]
    public void ImagesWithProfilesPassVeraPdf() => CheckPage(page => page.Content().Column(column =>
    {
        column.Item().Width(48).Image(ProfiledImages.Jpeg(TestImages.Bytes("grey.jpg"), TestProfiles.Grey));
        column.Item().Width(48).Image(ProfiledImages.Jpeg(TestImages.Bytes("rgb.jpg"), TestProfiles.DisplayP3V2));
        column.Item().Width(48).Image(ProfiledImages.Png(new TestPngBuilder(8, 8, 3, 8).Palette((0, 0, 0), (255, 0, 0)).Build(), TestProfiles.DisplayP3V4));
        column.Item().Width(48).Image(ProfiledImages.Png(new TestPngBuilder(8, 8, 6, 8).Build(), TestProfiles.DisplayP3V4));
    }));

    // One cluster, and so one line, of 20,001 glyphs: more than one PDF string may hold.
    [Fact]
    public void ALineOf20000MarksPasses() => CheckPage(page => page.Content().Text("e" + new string((char)0x0301, 20000)));

    [Fact]
    public void ATinyLineOnAHugePagePasses() => CheckPage(page =>
    {
        page.Size(14000, 100);
        page.Content().Text(new string('l', 40000)).FontSize(0.5);
    });

    // The space between two glyphs comes out as 1,000,000,000,000, which is no 32-bit integer.
    [Fact]
    public void AnAbsurdLetterSpacingPasses() => CheckPage(page => page.Content().Text("ab cd").LetterSpacing(-1e9));

    [Fact]
    public void PagesAtTheLimitsPass() => Check(
        Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Conformance(PdfConformance.PdfA2b));
            document.Page(page => page.Size(3, 3));
            document.Page(page =>
            {
                page.Size(14400, 14400);
                page.Content().Text("groß").FontSize(1000);
            });
        }),
        "2b");

    // A font that may be embedded but not subset goes in whole, with a CIDToGIDMap of its own.
    [Fact]
    public void AWholeFontPasses()
    {
        var bytes = File.ReadAllBytes(TestFonts.NotoSansPath("Regular"));
        BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(TableOffset(bytes, "OS/2") + 8), 0x0100); // fsType: no subsetting
        var fonts = new FontRegistry().Register("Noto Sans", bytes);

        var path = Check(
            Document.Create(document =>
            {
                document.Settings(settings => settings.Fonts(fonts).Conformance(PdfConformance.PdfA2b));
                document.Page(page =>
                {
                    page.Content().Column(column =>
                    {
                        column.Item().Text("Ganz eingebettet: Ğğ Ёё");
                        column.Item().PageBreak();
                        column.Item().Text("Zweite Seite");
                    });
                    page.Footer().Text(text =>
                    {
                        text.PageNumber();
                        text.Span(" / ");
                        text.PageCount();
                    });
                });
            }),
            "2b");

        Assert.False(Assert.Single(Poppler.ListFonts(path)).Subset);
    }

    [Fact]
    public void AwkwardMetadataPasses() => Check(
        Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Conformance(PdfConformance.PdfA2b));
            document.Metadata(metadata => metadata
                .Title("<?xpacket begin=\"\" id=\"W5M0MpCehiHzreSzNTczkc9d\"?><x:xmpmeta xmlns:x=\"adobe:ns:meta/\"/><?xpacket end=\"w\"?>")
                .Author("a\r\nb\rc\nd\te <&]]>")
                .Subject(new string('s', 32767))
                .Keywords(" ")
                .Creator("A " + char.ConvertFromUtf32(0x1F600) + (char)1 + (char)0xD83D)
                .Language("en"));
            document.Page(page => page.Content().Text("Hallo"));
        }),
        "2b");

    [Fact]
    public void ABarePagePasses() => Check(
        Document.Create(document =>
        {
            document.Settings(settings => settings.Conformance(PdfConformance.PdfA2b).Deterministic().Compression(CompressionLevel.NoCompression));
            document.Page(_ => { });
        }),
        "2b");

    [Fact]
    public void AttachmentsPass() => CheckAttachments(
        CompressionLevel.Optimal,
        [
            new("factur-x.xml", "<a>\r\n</a>"u8.ToArray(), "text/xml", "Factur-X invoice", AttachmentRelationship.Alternative, Date),
            new("Ağrı – Счёт.pdf", InnerPdf(), "application/pdf", null, AttachmentRelationship.Supplement, null),
        ]);

    [Fact]
    public void UncompressedAttachmentsPass() => CheckAttachments(
        CompressionLevel.NoCompression,
        [
            new("factur-x.xml", "<a>\r\n</a>"u8.ToArray(), "text/xml", "Factur-X invoice", AttachmentRelationship.Alternative, Date),
            new("Ağrı – Счёт.pdf", InnerPdf(), "application/pdf", null, AttachmentRelationship.Supplement, null),
            new("alle.bin", EveryByte, "a/b", null, AttachmentRelationship.Data, null),
        ]);

    // Each one closest to some limit. A file without a date of its own gets the document's.
    [Fact]
    public void AwkwardAttachmentsPass() => CheckAttachments(
        CompressionLevel.SmallestSize,
        [
            new("leer.bin", Array.Empty<byte>(), "application/octet-stream", "", AttachmentRelationship.Unspecified, null),
            new(new string('ğ', 255), "1"u8.ToArray(), "text/" + new string('a', 122), new string('d', 32767), AttachmentRelationship.Source, null),
            new(char.ConvertFromUtf32(0x1F600) + ".txt", "2"u8.ToArray(), "a/b", "<?xpacket end=\"w\"?>", AttachmentRelationship.Data, null),
            new("ä.txt", "3"u8.ToArray(), "a/b", "é" + (char)0xD83D, AttachmentRelationship.Alternative, null),
            new("ö.txt", "4"u8.ToArray(), "A.+-_/9", null, AttachmentRelationship.Supplement, null),
            new("_.txt", "5"u8.ToArray(), "a/b", null, AttachmentRelationship.Unspecified, DateTimeOffset.MinValue),
            new(" a (1) [b] {c} #%.txt ", "6"u8.ToArray(), "a/b", "\\(", AttachmentRelationship.Unspecified, DateTimeOffset.MaxValue),
        ]);

    // Their bytes aren't read back, because pdfdetach takes a process for each file. The other tests do it.
    [Fact]
    public void ManyAttachmentsPass()
    {
        var names = Enumerable.Range(0, 300).Select(i => $"{i}.txt").ToList();

        var path = Check(
            Document.Create(document =>
            {
                document.Settings(settings => settings.Conformance(PdfConformance.PdfA3b));
                document.Page(_ => { });
                names.ForEach(name => document.Attachment(name, Encoding.ASCII.GetBytes(name)));
            }),
            "3b");

        Assert.Equal(names.Order(StringComparer.Ordinal), Qpdf.AttachmentNames(path));
    }

    // P3.19 review, minor 3: graphics states nested as deep as PDF/A allows, 28, one for each rounded card, pass.
    // ConformanceTests checks that a 29th is refused.
    [Fact]
    public void GraphicsStatesNestedAsDeepAsPdfAAllowsPass() => CheckPage(page =>
    {
        var container = page.Content();
        for (var i = 0; i < 28; i++)
        {
            container = container.CornerRadius(6).Background(Color.FromHex("#EEEEEE")).Padding(4);
        }

        container.Text("Tief");
    });

    // Attached through the public API, checked as PDF/A-3b and by qpdf, and taken out again by qpdf and poppler.
    private static void CheckAttachments(CompressionLevel level, PdfAttachment[] attachments, [CallerMemberName] string name = "")
    {
        var path = Check(
            Document.Create(document =>
            {
                document.Settings(settings => settings.Fonts(Fonts).Conformance(PdfConformance.PdfA3b).Deterministic().Compression(level));
                document.Metadata(metadata => metadata.CreationDate(Date));
                document.Page(page => page.Content().Text("Anlagen"));
                foreach (var attachment in attachments)
                {
                    document.Attachment(attachment.FileName, attachment.Content.ToArray(), file =>
                    {
                        file.MimeType(attachment.MimeType).Relationship(attachment.Relationship);
                        if (attachment.Description is { } description)
                        {
                            file.Description(description);
                        }

                        if (attachment.ModificationDate is { } date)
                        {
                            file.ModificationDate(date);
                        }
                    });
                }
            }),
            "3b",
            name);

        var files = EmbeddedFile.ReadAll(path).ToDictionary(file => file.Name, file => file.Content, StringComparer.Ordinal);
        Assert.Equal(attachments.Length, files.Count);
        Assert.All(attachments, attachment => Assert.Equal(attachment.Content.ToArray(), files[attachment.FileName]));
    }

    private static byte[] InnerPdf() => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Deterministic().Compression(CompressionLevel.NoCompression));
        document.Metadata(metadata => metadata.Title("Innen"));
        document.Page(page => page.Content().Text("Innen"));
    }).ToBytes();

    private static void CheckPage(Action<PageBuilder> compose, [CallerMemberName] string name = "") => Check(
        Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Conformance(PdfConformance.PdfA2b));
            document.Page(compose);
        }),
        "2b",
        name);

    // Saves the file, checks it with veraPDF and qpdf, and returns its path.
    private static string Check(Document document, string flavour, [CallerMemberName] string name = "")
    {
        var path = GeneratedFiles.SaveAs(document.ToBytes(), $"-{flavour}.pdf", name: name);
        VeraPdf.Check(path, flavour);
        Qpdf.Check(path);
        return path;
    }

    private static int TableOffset(byte[] font, string tag)
    {
        for (var record = 12; ; record += 16)
        {
            if (Encoding.ASCII.GetString(font, record, 4) == tag)
            {
                return BinaryPrimitives.ReadInt32BigEndian(font.AsSpan(record + 8));
            }
        }
    }
}
