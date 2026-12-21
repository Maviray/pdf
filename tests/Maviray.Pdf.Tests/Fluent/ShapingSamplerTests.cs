using System.Globalization;
using System.Text;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// The shaping sampler of RG-02 (P3 kerning, ligatures and benchmarks spec; P3.5 plan, rulings 5 and 6), in Noto Sans at
// 12 pt on A5 pages with margins of 36, kerned and ligated by default.
// - Page 1 kerns Latin, Cyrillic and Greek pairs, in regular and bold, each line once more with Kerning(false), and
//   AVATAR both ways, to measure. It forms fi, fl, ff, ffi and ffl, in regular and bold, and none where none may form:
//   across a soft hyphen, U+200C and a span change, with letter spacing, and with Ligatures(false). Then Turkish fiyat,
//   whose fi keeps the dot on its i, and f\u0131r\u0131n, where Noto Sans has no ligature.
// - Page 2 justifies a paragraph full of kerned pairs and ligatures, 250 pt wide, and cuts a word in a column 30 pt
//   wide, where a cut after its first f would fall inside its ff ligature, so it falls before it (the P3.5 review's
//   Important 1).
public sealed class ShapingSamplerTests
{
    private const double Left = 36;
    private const double JustifiedRight = Left + 250;

    // Noto Sans Regular kerns AVATAR's pairs by -40, -40, -70, -70 and 0 units of 1,000 (P3.3 plan, ruling 1).
    private const double AvatarKerning = -220 * 12 / 1000.0;

    private const string KerningLine = "AV To Ty Wa LT \u0422\u0410 \u0422\u0443 \u03A4\u03B1 \u03A4\u03BF";
    private const string LigatureLine = "fi fl ff ffi ffl office waffle fluffy";
    private const string Turkish = "fiyat f\u0131r\u0131n";
    private const string NarrowLabel = "A narrow column, 30 pt wide";
    private const string NarrowWord = "Schifffahrtsgesellschaft";

    private const string Justified =
        "Toffee, Waffeln und Kaffee: Die AVATAR Office GmbH liefert t\u00E4glich frische Ware nach Tokyo und Warschau. " +
        "Viele Auftr\u00E4ge, offizielle Tarife und flexible Vertr\u00E4ge werden p\u00FCnktlich erf\u00FCllt. " +
        "Wir danken Ihnen f\u00FCr Ihr Vertrauen und freuen uns auf Ihre Fragen zu Lieferung und Zahlung.";

    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    [Fact]
    public void TheShapingSamplerPassesItsChecks()
    {
        var diagnostics = new List<Diagnostic>();
        var path = GeneratedFiles.Save(Sampler(diagnostics).ToBytes());
        var (firstPage, secondPage) = (PageOneWords(), PageTwoWords());

        // Page 1's words, one to a line, for the viewer check's copy test. Its ligatures are all on page 1, and page 2's
        // cut word copies out in pieces.
        GeneratedFiles.SaveAs(Encoding.UTF8.GetBytes(string.Join('\n', firstPage) + "\n"), ".txt");

        Qpdf.Check(path);
        Assert.Equal("2", Poppler.Info(path)["Pages"]);
        Assert.Empty(diagnostics);

        // The words pdftotext and PDFium copy are the source's, the ligatures' letters among them.
        var pages = Poppler.ExtractText(path).Split('\f');
        Assert.Equal(firstPage, Words(pages[0]));
        CheckPageTwo(Words(pages[1]), secondPage);
        Assert.Equal(firstPage, Words(Pdfium.Text(path, 1)));
        CheckPageTwo(Words(Pdfium.Text(path, 2)), secondPage);

        CheckKerning(Poppler.Words(path, 1));
        CheckJustification(Lines(Poppler.Words(path, 2)));

        // Its renders against the approved ones (VR-01).
        Renders.Check(path, "shaping-sampler", Renderer.Poppler, Renderer.Pdfium);
    }

    // AVATAR kerned is narrower than unkerned by the font's value.
    private static void CheckKerning(IReadOnlyList<PdfWord> words)
    {
        var avatars = words.Where(word => word.Text == "AVATAR").ToArray();
        Assert.Equal(2, avatars.Length);
        var kerned = avatars[0].XMax - avatars[0].XMin;
        var plain = avatars[1].XMax - avatars[1].XMin;
        Assert.True(
            Math.Abs(kerned - plain - AvatarKerning) <= 0.01,
            string.Create(CultureInfo.InvariantCulture, $"AVATAR is {kerned} pt kerned and {plain} pt plain, where it should differ by {AvatarKerning}."));
    }

    // Each justified line but the last ends at the column's right edge.
    private static void CheckJustification(List<PdfWord[]> lines)
    {
        var first = lines.FindIndex(line => line[0].Text == "Toffee,");
        var label = lines.FindIndex(line => line[0].Text == "A");
        Assert.True(first > 0 && label > first + 2, $"The justified paragraph runs from line {first} to {label}.");
        for (var i = first; i < label - 1; i++)
        {
            var right = lines[i].Max(word => word.XMax);
            Assert.True(
                Math.Abs(right - JustifiedRight) <= 0.05,
                string.Create(CultureInfo.InvariantCulture, $"Justified line {i - first + 1}, '{string.Join(' ', lines[i].Select(word => word.Text))}', ends at {right}."));
        }

        Assert.True(lines[label - 1].Max(word => word.XMax) < JustifiedRight - 5, "The paragraph's last line is justified too.");
    }

    // Page 2's words: the heading, the paragraph and the label, then the narrow column's pieces, which join to its word.
    private static void CheckPageTwo(string[] words, List<string> expected)
    {
        Assert.Equal(expected, words[..expected.Count]);
        var pieces = words[expected.Count..];
        Assert.True(pieces.Length >= 2, $"The narrow word is in {pieces.Length} pieces.");
        Assert.Equal(NarrowWord, string.Concat(pieces));

        // The column would cut Schif|f, inside the ff ligature, so the cut falls before it (KL-02; the P3.5 review's
        // Important 1).
        Assert.Equal("Schi", pieces[0]);
    }

    private static List<string> PageOneWords() =>
    [
        "Kerning",
        .. Words(KerningLine), .. Words(KerningLine), .. Words(KerningLine), .. Words(KerningLine),
        "AVATAR", "AVATAR",
        "Ligatures",
        .. Words(LigatureLine), .. Words(LigatureLine),
        "No", "ligatures",
        "Auflage", "Auflage", "Auflage",
        "office", "office",
        "Turkish",
        .. Words(Turkish),
    ];

    private static List<string> PageTwoWords() => ["Justified", .. Words(Justified), .. Words(NarrowLabel)];

    private static string[] Words(string text) => text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>A page's words in lines, from the top, each from the left.</summary>
    private static List<PdfWord[]> Lines(IReadOnlyList<PdfWord> words) =>
        [.. words.GroupBy(word => Math.Round(word.YMin, 1)).OrderBy(line => line.Key).Select(line => line.OrderBy(word => word.XMin).ToArray())];

    /// <summary>The sampler. Its diagnostics are added to <paramref name="diagnostics"/>.</summary>
    [Fact]
    public void TheShapingSamplerWithObjectStreamsPassesItsChecks()
    {
        var plainPath = GeneratedFiles.SaveAs(Sampler([]).ToBytes(), "-without.pdf");
        var packed = Sampler([], objectStreams: true).ToBytes();

        ObjectStreamsCheck.Check(plainPath, packed, [Renderer.Poppler, Renderer.Pdfium]);
        Assert.Equal(packed, Sampler([], objectStreams: true).ToBytes());
    }

    private static Document Sampler(List<Diagnostic> diagnostics, bool objectStreams = false) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Deterministic().ObjectStreams(objectStreams).OnDiagnostic(diagnostics.Add));
        document.Page(page =>
        {
            page.Size(PageSize.A5);
            page.Margin(36);
            page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(12).LineHeight(1.25));
            page.Content().Column(column =>
            {
                Heading(column, "Kerning");
                column.Item().Text(KerningLine);
                column.Item().Text(KerningLine).Kerning(false);
                column.Item().Text(KerningLine).Bold();
                column.Item().Text(KerningLine).Bold().Kerning(false);
                column.Item().Text("AVATAR");
                column.Item().Text("AVATAR").Kerning(false);

                Heading(column, "Ligatures");
                column.Item().Text(LigatureLine);
                column.Item().Text(LigatureLine).Bold();

                Heading(column, "No ligatures");
                column.Item().Text(text =>
                {
                    text.Span("Auf\u00ADlage Auf\u200Clage ");
                    text.Span("Au");
                    text.Span("flage");
                });
                column.Item().Text(text =>
                {
                    text.Span("office").LetterSpacing(0.04);
                    text.Span(" ");
                    text.Span("office").Ligatures(false);
                });

                Heading(column, "Turkish");
                column.Item().Text(Turkish);

                column.Item().PageBreak();
                Heading(column, "Justified");
                column.Item().Width(250).Text(text => text.Justify().Span(Justified));
                column.Item().PaddingTop(12).Text(NarrowLabel);
                column.Item().Width(30).Text(NarrowWord);
            });
        });
    });

    private static void Heading(ColumnBuilder column, string text) => column.Item().PaddingTop(6).Text(text).FontSize(14).Bold();
}
