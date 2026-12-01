using System.Buffers.Binary;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Text;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// What a conforming document may hold, checked with veraPDF (E-09): ordinary content, and the unusual content that comes
// closest to what PDF/A forbids. ConformanceTests checks what is refused.
public sealed class ConformanceVeraPdfTests
{
    private static readonly FontRegistry Fonts = new FontRegistry()
        .Register("Noto Sans", File.ReadAllBytes(TestFonts.NotoSansPath("Regular")))
        .Register("Noto Sans", File.ReadAllBytes(TestFonts.NotoSansPath("Bold")))
        .Register("Noto Sans", File.ReadAllBytes(TestFonts.NotoSansPath("Italic")));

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
