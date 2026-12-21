using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// The typography sampler of GT-02: what the invoice doesn't cover.
// - Page 1 justifies paragraphs in German, Turkish, Russian and Greek (TX-02): underlined words across stretched spaces,
//   lines that end at a line feed, U+00A0, which stretches, and U+202F, which doesn't. A narrow column holds a line with
//   no stretchable space.
// - Page 2 draws ✓, ✗, ≤, ≥ and → from DejaVu Sans, Noto Sans' fallback (TX-04), in regular and bold, in running text
//   and in a table, with a cluster whose mark only the fallback has, and a character no font has.
// - Pages 3 to 7 split four paragraphs, or move them whole (TX-03). The grey boxes' heights, which leave each paragraph
//   its room, are measured in the P2.23 plan, ruling 4.
// Pages are A5 with margins of 36, and lines of 12 pt.
public sealed class TypographySamplerTests
{
    private const double Left = 36;
    private const double Right = 419.5276 - 36;
    private const double NarrowRight = Left + 160;

    // Noto Sans' U+0020 at 10 pt, and its U+202F: 260 and 166 thousandths of an em.
    private const double PlainSpace = 2.6;
    private const double NarrowNoBreakSpace = 1.66;

    // Page 1's lines from the top (P2.23 plan, ruling 5): H a heading or label; J ends at the right margin; L ends short
    // of it; N ends at the narrow column's edge; l ends short of that.
    private const string LineKinds = "HHJJJJLLJLHJJJLHJJJJLHJJJLHlNNl";

    // The characters only the fallback draws.
    private const string FallbackCharacters = "✓✗≤≥→\u20D7";

    private const string Heading = "Justified text";
    private const string NarrowLabel = "A narrow column, 160 pt wide";
    private const string NarrowText = "Versicherungssumme 1\u202F234\u202F567\u202F890\u202F123\u202F456\u202F789 Euro für alle Verträge dieser Art und jede Laufzeit.";
    private const string FallbackHeading = "Fallback fonts";

    private static readonly FontRegistry Fonts = new FontRegistry()
        .RegisterNotoSans()
        .Register("DejaVu Sans", File.ReadAllBytes(TestFonts.DejaVuSansPath("Regular")))
        .Register("DejaVu Sans", File.ReadAllBytes(TestFonts.DejaVuSansPath("Bold")), FontWeight.Bold);

    private static readonly Regex CaseLine = new(@"Case (\d), line (\d) of \d", RegexOptions.CultureInvariant);

    // Each language's label and its paragraph's spans. The German's second span is underlined.
    private static readonly (string Label, string[] Spans)[] Paragraphs =
    [
        ("German",
        [
            "Der Auftragnehmer erbringt die vereinbarten Leistungen sorgfältig und nach dem Stand der Technik. ",
            "Zahlungen sind innerhalb von dreißig Tagen ohne Abzug fällig",
            ", Teilbeträge wie 12\u202F345,67\u00A0€ werden gesondert ausgewiesen. Mängel sind unverzüglich anzuzeigen, z.\u00A0B. schriftlich oder per E-Mail, spätestens nach vierzehn Tagen.\nDiese Zeile endet an einem erzwungenen Umbruch.\nGerichtsstand ist der Sitz des Auftragnehmers, und es gilt ausschließlich das Recht der Bundesrepublik Deutschland.",
        ]),
        ("Turkish", ["Fatura bedeli, teslim tarihinden itibaren otuz gün içinde ve kesintisiz olarak ödenir. Iğdır, İstanbul ve Şişli şubelerimiz hafta içi her gün açıktır; sorularınız için müşteri hizmetlerimize yazılı olarak başvurabilirsiniz. Geç ödemelerde yasal faiz uygulanır ve ayrıca bildirilir."]),
        ("Russian", ["Исполнитель обязуется выполнить работы качественно и в согласованные сроки. Оплата производится в течение тридцати дней с даты выставления счёта без каких-либо удержаний. Претензии по качеству принимаются в письменной форме не позднее четырнадцати дней после приёмки работ."]),
        ("Greek", ["Ο ανάδοχος αναλαμβάνει την εκτέλεση των εργασιών σύμφωνα με τους όρους της σύμβασης και τους κανόνες της τέχνης. Η πληρωμή γίνεται εντός τριάντα ημερών από την έκδοση του τιμολογίου χωρίς καμία έκπτωση. Οι αξιώσεις υποβάλλονται εγγράφως."]),
    ];

    // The running text's spans. The second is bold.
    private static readonly string[] FallbackSpans =
    [
        "Lieferung ✓ und Montage ✗ sind im Angebot getrennt aufgeführt. Die Zahlungsfrist beträgt ≤ 30 Tage, der Rabatt ≥ 2 % bei Zahlung innerhalb von zehn Tagen; weitere Bedingungen → Seite 2. Der Vektor v\u20D7 trägt einen kombinierenden Pfeil aus der Ersatzschrift, und das Zeichen \u4E2D hat keine der beiden Schriften. ",
        "Fett: Lieferung ✓, Montage ✗, Frist ≤ 30, Rabatt ≥ 2, weiter →.",
        " Diese letzten Wörter enthalten kein Symbol und stehen im selben Zeilenabstand wie alle anderen.",
    ];

    // The table's rows. The first is its header, and the first and the last are bold. No cell is a number, a space and a
    // short word, such as "2 %", which pdftotext's flow text joins (P2.23 plan, ruling 4).
    private static readonly string[][] TableRows =
    [
        ["Leistung", "Standard", "Premium"],
        ["Lieferung", "✓", "✓"],
        ["Montage", "✗", "✓"],
        ["Zahlungsziel", "≤ 30 Tage", "≤ 60 Tage"],
        ["Rabatt", "≥ 2 Prozent", "≥ 5 Prozent"],
        ["Bedingungen", "→ Seite 2", "→ Seite 3"],
        ["Empfehlung", "✗ nein", "✓ ja"],
    ];

    // Each case's box height, label, lines and settings (P2.23 plan, ruling 4).
    private static readonly (double Height, string Label, int Lines, Action<TextBuilder> Settings)[] Cases =
    [
        (457, "Case 1, with the defaults: room for five lines.", 6, _ => { }),
        (433, "Case 2, with Orphans(1) and Widows(1): room for five lines.", 6, text => text.Orphans(1).Widows(1)),
        (481, "Case 3, with Orphans(3): room for two lines.", 6, text => text.Orphans(3)),
        (421, "Case 4, three lines with the defaults: room for two lines.", 3, _ => { }),
    ];

    // Pages 3 to 7: the case lines on each, in order, and the case whose label it holds, 0 for none.
    private static readonly ((int Case, int Line)[] Lines, int Label)[] CasePages =
    [
        ([(1, 1), (1, 2), (1, 3), (1, 4)], 1),
        ([(1, 5), (1, 6), (2, 1), (2, 2), (2, 3), (2, 4), (2, 5)], 2),
        ([(2, 6)], 3),
        ([(3, 1), (3, 2), (3, 3), (3, 4), (3, 5), (3, 6)], 4),
        ([(4, 1), (4, 2), (4, 3)], 0),
    ];

    [Fact]
    public void TheTypographySamplerPassesItsChecks()
    {
        var diagnostics = new List<Diagnostic>();
        var path = GeneratedFiles.Save(Sampler(diagnostics).ToBytes());
        var firstPage = PageOneWords();

        // Page 1's words, one to a line, for the viewer check's copy test.
        GeneratedFiles.SaveAs(Encoding.UTF8.GetBytes(string.Join('\n', firstPage) + "\n"), ".txt");

        Qpdf.Check(path);
        Assert.Equal("7", Poppler.Info(path)["Pages"]);

        var missing = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticKind.MissingGlyph, missing.Kind);
        Assert.Equal("NotoSans-Regular has no glyph for U+4E2D, which draws as .notdef.", missing.Message);
        Assert.Equal(
            ["DejaVuSans", "DejaVuSans-Bold", "NotoSans-Bold", "NotoSans-Regular"],
            Poppler.ListFonts(path).Select(font => font.Name.Split('+')[^1]).Order(StringComparer.Ordinal));

        var pages = Poppler.ExtractText(path).Split('\f');
        Assert.All(pages, page => Assert.DoesNotContain("  ", page, StringComparison.Ordinal));
        Assert.Equal(firstPage, Words(pages[0]));
        CheckPageTwoWords(Words(pages[1]));
        CheckLines(Lines(Poppler.Words(path, 1)));
        CheckCases(pages);
        CheckFallbackSpacing(Poppler.Words(path, 2));

        // What Chrome's viewer copies. PDFium generates a space beside a wide gap whose neighbour isn't U+0020, so a
        // widened U+00A0 that copied as itself would copy as two spaces (P2.23 plan, Task 6).
        CheckPdfiumCopy(Pdfium.Text(path, 1), firstPage);

        // Its renders against the approved ones (VR-01).
        Renders.Check(path, "typography-sampler", Renderer.Poppler, Renderer.Pdfium);
    }

    /// <summary>Page 1's words, in order: the heading, each label and paragraph, and the narrow column's.</summary>
    private static List<string> PageOneWords() =>
    [
        .. Words(Heading),
        .. Paragraphs.SelectMany(paragraph => Words(paragraph.Label).Concat(Words(string.Concat(paragraph.Spans)))),
        .. Words(NarrowLabel),
        .. Words(NarrowText),
    ];

    // The heading's and the running text's words in order, then the table's, which pdftotext reads column by column.
    private static void CheckPageTwoWords(string[] words)
    {
        string[] running = [.. Words(FallbackHeading), .. Words(string.Concat(FallbackSpans))];
        Assert.True(words.Length >= running.Length, $"Page 2 has {words.Length} words.");
        Assert.Equal(running, words[..running.Length]);
        Assert.Equal(
            TableRows.SelectMany(row => row.SelectMany(Words)).Order(StringComparer.Ordinal),
            words[running.Length..].Order(StringComparer.Ordinal));
    }

    private static void CheckLines(List<PdfWord[]> lines)
    {
        Assert.Equal(LineKinds.Length, lines.Count);
        for (var i = 0; i < lines.Count; i++)
        {
            var (left, right) = (lines[i].Min(word => word.XMin), lines[i].Max(word => word.XMax));
            var at = string.Create(CultureInfo.InvariantCulture, $"Line {i + 1} of page 1, '{string.Join(' ', lines[i].Select(word => word.Text))}', runs from {left} to {right}.");
            Assert.True(Math.Abs(left - Left) <= 0.5, at);
            Assert.True(
                LineKinds[i] switch
                {
                    'J' => Math.Abs(right - Right) <= 0.5,
                    'L' => right < Right - 5,
                    'N' => Math.Abs(right - NarrowRight) <= 0.5,
                    'l' => right < NarrowRight - 5,
                    _ => true,
                },
                at);
        }

        // U+00A0 stretches as U+0020 does: line 6's gaps, the one in "z. B." among them, are all the same.
        Assert.Equal(["ausgewiesen.", "Mängel", "sind", "unverzüglich", "anzuzeigen,", "z.", "B.", "schriftlich", "oder"], lines[5].Select(word => word.Text));
        var stretched = Gaps(lines[5]);
        Assert.All(stretched, gap => Assert.Equal(stretched[0], gap, 0.01));
        Assert.True(stretched[0] > PlainSpace + 0.1, $"Line 6's spaces are {stretched[0]} wide.");

        // U+202F doesn't: the number's gaps on line 29 keep its advance, while the two spaces after it stretch.
        Assert.Equal(["1", "234", "567", "890", "123", "456", "789", "Euro", "für"], lines[28].Select(word => word.Text));
        var number = Gaps(lines[28]);
        Assert.All(number[..6], gap => Assert.Equal(NarrowNoBreakSpace, gap, 0.01));
        Assert.Equal(number[6], number[7], 0.01);
        Assert.True(number[6] > PlainSpace + 0.1, $"Line 29's spaces are {number[6]} wide.");
    }

    // Pages 3 to 7: the lines TX-03 leaves on each page, and the cases' labels.
    private static void CheckCases(string[] pages)
    {
        for (var n = 3; n <= 7; n++)
        {
            var (lines, label) = CasePages[n - 3];
            var found = CaseLine.Matches(pages[n - 1])
                .Select(match => (int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture), int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture)))
                .ToArray();
            Assert.True(lines.SequenceEqual(found), $"Page {n} holds the case lines {string.Join(", ", found)}.");
            if (label > 0)
            {
                Assert.Contains(Cases[label - 1].Label, pages[n - 1], StringComparison.Ordinal);
            }
        }
    }

    // Lines with fallback glyphs are as far apart as lines without, and each fallback glyph stands on its line's baseline.
    private static void CheckFallbackSpacing(IReadOnlyList<PdfWord> words)
    {
        var fallback = words.Where(word => word.Text.IndexOfAny(FallbackCharacters.ToCharArray()) >= 0).ToList();
        var tops = words.Except(fallback).GroupBy(word => Math.Round(word.YMin, 1)).Select(line => line.Min(word => word.YMin)).Order().ToArray();

        // The heading, the running text's 7 lines and the table's 7 rows.
        Assert.Equal(15, tops.Length);
        Assert.All(Gaps(tops[1..8]), step => Assert.Equal(12, step, 0.01));
        Assert.All(Gaps(tops[8..]), step => Assert.Equal(12, step, 0.01));

        // pdftotext puts a word's top at its font's ascent above the baseline, and DejaVu Sans' is 1.4 pt lower than Noto
        // Sans' at 10 pt. So a fallback word on its line's baseline has its top 1.4 pt below that line's.
        var lineOf = fallback.ConvertAll(word => Array.FindIndex(tops, top => Math.Abs(word.YMin - 1.4 - top) <= 0.01));
        Assert.All(lineOf, line => Assert.True(line > 0, "A fallback word isn't on a line's baseline."));
        // The running text's lines 4 and 7 have no fallback glyph: line 4's U+4E2D draws from Noto Sans, as its empty box.
        Assert.Equal([1, 2, 3, 5, 6], lineOf.Where(line => line <= 7).Distinct().Order());
    }

    private static void CheckPdfiumCopy(string text, List<string> words)
    {
        Assert.Equal(words, Words(text));
        var doubled = text.Split('\n').Select(line => line.Trim()).Where(line => Regex.IsMatch(line, @"\s\s")).ToList();
        Assert.True(
            doubled.Count == 0,
            "PDFium copies two spaces in a row on page 1: " + string.Join(" | ", doubled.Select(line => string.Concat(line.Select(c => char.IsWhiteSpace(c) && c != ' ' ? $"<U+{(int)c:X4}>" : c.ToString())))));
    }

    private static string[] Words(string text) => text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Page 1's words in lines, from the top, each from the left.</summary>
    private static List<PdfWord[]> Lines(IReadOnlyList<PdfWord> words) =>
        [.. words.GroupBy(word => Math.Round(word.YMin, 1)).OrderBy(line => line.Key).Select(line => line.OrderBy(word => word.XMin).ToArray())];

    private static double[] Gaps(PdfWord[] line) => [.. line.Zip(line.Skip(1), (before, after) => after.XMin - before.XMax)];

    private static double[] Gaps(double[] values) => [.. values.Zip(values.Skip(1), (before, after) => after - before)];

    /// <summary>The sampler. Its diagnostics are added to <paramref name="diagnostics"/>.</summary>
    [Fact]
    public void TheTypographySamplerWithObjectStreamsPassesItsChecks()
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
            page.DefaultTextStyle(style => style.FontFamily("Noto Sans", "DejaVu Sans").FontSize(10).LineHeight(1.2));
            page.Content().Column(column =>
            {
                JustifiedPage(column);
                column.Item().PageBreak();
                FallbackPage(column);
                column.Item().PageBreak();
                for (var number = 1; number <= Cases.Length; number++)
                {
                    var (height, label, lines, settings) = Cases[number - 1];
                    column.Item().Height(height).Background(Color.FromHex("#EEEEEE")).Padding(4).Text(label);
                    column.Item().Text(text =>
                    {
                        settings(text);
                        text.Span(string.Join('\n', Enumerable.Range(1, lines).Select(line => string.Create(CultureInfo.InvariantCulture, $"Case {number}, line {line} of {lines}"))));
                    });
                }
            });
        });
    });

    private static void JustifiedPage(ColumnBuilder column)
    {
        column.Item().Text(Heading).FontSize(12).Bold();
        foreach (var (label, spans) in Paragraphs)
        {
            Label(column, label);
            column.Item().Text(text =>
            {
                text.Justify();
                for (var i = 0; i < spans.Length; i++)
                {
                    var span = text.Span(spans[i]);
                    if (i == 1)
                    {
                        span.Underline();
                    }
                }
            });
        }

        Label(column, NarrowLabel);
        column.Item().Width(160).Text(text => text.Justify().Span(NarrowText));
    }

    private static void FallbackPage(ColumnBuilder column)
    {
        column.Item().Text(FallbackHeading).FontSize(12).Bold();
        column.Item().PaddingTop(6).Text(text =>
        {
            for (var i = 0; i < FallbackSpans.Length; i++)
            {
                var span = text.Span(FallbackSpans[i]);
                if (i == 1)
                {
                    span.Bold();
                }
            }
        });
        column.Item().PaddingTop(6).Table(table =>
        {
            table.Columns(columns => columns.Flex().Fixed(90).Fixed(90));
            table.Header(header =>
            {
                foreach (var cell in TableRows[0])
                {
                    header.Cell().Text(cell).Bold();
                }
            });
            for (var row = 1; row < TableRows.Length; row++)
            {
                foreach (var cell in TableRows[row])
                {
                    var span = table.Cell().Text(cell);
                    if (row == TableRows.Length - 1)
                    {
                        span.Bold();
                    }
                }
            }
        });
    }

    private static void Label(ColumnBuilder column, string label) =>
        column.Item().PaddingTop(6).Text(label).FontColor(Color.FromHex("#666666"));
}
