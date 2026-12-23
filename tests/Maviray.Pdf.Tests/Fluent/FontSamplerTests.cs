using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// The font sampler of RG-02 (P3 CFF fonts, collections and system fonts spec; P3.28 plan, rulings 1 and 2), on two A5
// pages with margins of 36, as PDF/A-2b, in six fonts:
// - Noto Serif, a name-keyed CFF font, in two weights: justified and hyphenated German, and lines that kern and ligate,
//   each set again without kerning;
// - a cut of Noto Sans CJK SC, a CID-keyed CFF font: a Chinese paragraph whose Latin words fall back to Noto Serif;
// - face 1 of DejaVuSans.ttc, TrueType, and face 1 of NotoSerif.otc, CFF;
// - the same text in Noto Serif, CFF, and in Noto Sans, TrueType, side by side.
// Every embedded program is read back from the file alone, and fontTools checks each of its glyphs against the source
// glyph that its text has in the source font.
public sealed class FontSamplerTests
{
    // Check 6's tolerance for kerning, in points, and check 5's ceiling for the CJK program, in bytes.
    private const double KernTolerance = 0.01;
    private const int CjkProgramCeiling = 8_000;

    private const string Title = "Font sampler";
    private const string Intro =
        "OpenType fonts with CFF outlines, a CJK font with a fallback, faces from collections, and the same text in CFF and TrueType.";

    private const string NameKeyed = "Noto Serif, a name-keyed CFF font";
    private const string CidKeyed = "Noto Sans CJK SC, a CID-keyed CFF font";
    private const string FromCollections = "Faces from collections";
    private const string SideBySide = "The same text in CFF and TrueType";
    private const string DejaVuLabel = "DejaVu Sans Bold, face 1 of DejaVuSans.ttc. ";
    private const string NotoLabel = "Noto Serif Bold, face 1 of NotoSerif.otc. ";
    private const string CffLabel = "Noto Serif, CFF outlines";
    private const string TrueTypeLabel = "Noto Sans, TrueType outlines";

    private const string German =
        "Die Schifffahrtsgesellschaft ver\u00F6ffentlicht ihren Fahrplan: T\u00E4glich fahren F\u00E4hren von Kiel \u00FCber Flensburg nach "
        + "Kopenhagen. Offizielle Ausk\u00FCnfte erteilt das B\u00FCro am Hafen, wo es Fahrkarten, Platzreservierungen und "
        + "Fahrradstellpl\u00E4tze gibt. Wer p\u00FCnktlich zum Treffpunkt kommt, findet einen Platz auf dem Vorderdeck; versp\u00E4tete "
        + "Fahrg\u00E4ste warten auf die n\u00E4chste Abfahrt.";

    private const string GermanBold =
        "Auch an Feiertagen fahren die Schiffe p\u00FCnktlich ab; Fahrradstellpl\u00E4tze und Platzreservierungen best\u00E4tigt die "
        + "Schifffahrtsgesellschaft schriftlich. Treffpunkt ist der Anleger am Westufer, Tafel 7.";

    private const string KernLine = "AVATAR Tafel Vorwort Wasser Yacht office affluent flach finden";
    private const string KernWords = "AVATAR Tafel Vorwort Wasser Yacht";

    // Ideographs, CJK and fullwidth punctuation, fullwidth letters and digits, and Latin words. The cut font covers every
    // character of it.
    private const string Chinese =
        "\u4E3B\u4EFB\u4EE5\u4E3A\u4ECA\u4EE3\u4EBA\u4ECD\u4E50\u4E8E\u4E66\uFF1A\u4ED6\u4EEC\u4E3A\u4EC0\u4E48\u4E0D\u4E89\uFF1F\u4E00\u4E2A\u4EBA\u4E00\u4E2A\u4EF7\uFF0C\u4E70\u4E86\u4E5F\u4E0D\u4E8F\u3002\u4ED9\u4EBA\u4EAD\u4E0A\u4E91\u4E1D\u4E71\uFF0C\u4E5D\u4E08\u4E4B\u4E0B\u4E43\u4E1C\u4EAC\u3002"
        + "Maviray.Pdf \u4EE5 Noto Sans CJK SC \u4E0E Noto Serif \u4E3A PDF \u4E4B\u4E66\uFF0C\uFF30\uFF24\uFF26 \u4E0E \uFF12\uFF10\uFF12\uFF16 \u4E5F\u4E0D\u4E71\u3002";

    private const string Collection = "Gr\u00FC\u00DFe aus K\u00F6ln: office, affluent, AVATAR.";
    private const string Same =
        "Effiziente Abl\u00E4ufe f\u00FCr Ihr B\u00FCro: Angebote, Auftr\u00E4ge und Lieferscheine entstehen in einem Schritt, auf Wunsch auch "
        + "als Datei f\u00FCr die Archivierung.";

    private const char SoftHyphen = '\u00AD';
    private const char SoftHyphenMarker = '\uFFFE';

    private static readonly Color Ink = Color.FromHex("#1F2937");
    private static readonly Color Accent = Color.FromHex("#1F4E79");

    private static readonly FontRegistry Fonts = new FontRegistry()
        .RegisterNotoSans()
        .Register("Noto Serif", TestFonts.NotoSerifPath("Regular"))
        .Register("Noto Serif", TestFonts.NotoSerifPath("Bold"))
        .Register("Noto Sans CJK SC", TestFonts.NotoSansCjkCutPath())
        .Register("DejaVu Sans TTC", TestFonts.DejaVuSansCollectionPath(), 1)
        .Register("Noto Serif OTC", TestFonts.NotoSerifCollectionPath(), 1);

    private static readonly HyphenationRegistry Patterns = new HyphenationRegistry().RegisterDefaultPatterns();

    // Ruling 1's fonts, in the order the pages first draw them, which is pdffonts' order.
    private static readonly SampledFont[] SampledFonts =
    [
        new("NotoSerif-Bold", true, TestFonts.NotoSerifPath("Bold"), 0, 53, 1, 0),
        new("NotoSerif-Regular", true, TestFonts.NotoSerifPath("Regular"), 0, 61, 1, 0),
        new("NotoSansCJKsc-Regular", true, TestFonts.NotoSansCjkCutPath(), 0, 48, 5, 0),
        new("DejaVuSans-Bold", false, TestFonts.DejaVuSansCollectionPath(), 1, 32, 0, 1),
        new("NotoSerif-Bold", true, TestFonts.NotoSerifCollectionPath(), 1, 33, 1, 0),
        new("NotoSans-Regular", false, TestFonts.NotoSansPath("Regular"), 0, 35, 0, 2),
    ];

    // Each page's source strings, in order (check 3).
    private static readonly string[][] SourceStrings =
    [
        [Title, Intro, NameKeyed, German, GermanBold, KernLine, KernWords, KernLine, KernWords, CidKeyed, Chinese, "Font sampler, page 1"],
        [FromCollections, DejaVuLabel + Collection, NotoLabel + Collection, SideBySide, CffLabel, Same, TrueTypeLabel, Same, "Font sampler, page 2"],
    ];

    // The kerning of AVATAR, Tafel, Vorwort, Wasser and Yacht at 10 pt, in points: the sum of each word's pairs in
    // fontTools' GPOS pairs of Noto Serif Regular and Bold (fonttools_check.py layout), at 10 pt for 1,000 units (check 6).
    private static readonly double[] RegularKerning = [-2.80, -0.30, -0.60, -0.70, -0.60];
    private static readonly double[] BoldKerning = [-2.80, -0.30, -0.60, -0.64, -0.60];

    // The words each page's raw text splits at a line's end, at |, in order (check 6).
    private static readonly string[][] Splits =
    [
        ["ei|nen", "Fahrradstell|pl\u00E4tze"],
        ["afflu|ent", "Liefer|scheine", "An|gebote", "Ar|chivierung"],
    ];

    [Fact]
    public void TheFontSamplerPassesItsChecks()
    {
        var diagnostics = new List<Diagnostic>();
        var bytes = Sampler(diagnostics).ToBytes();
        var path = GeneratedFiles.Save(bytes);

        // Each page's source strings, one to a line, and a blank line between the pages, for the viewer check's copy test.
        GeneratedFiles.SaveAs(
            Encoding.UTF8.GetBytes(string.Join('\n', SourceStrings.Select(strings => string.Concat(strings.Select(line => line + "\n"))))),
            ".txt");

        // 1. The file.
        Qpdf.Check(path);
        Assert.Equal("2", Poppler.Info(path)["Pages"]);
        Assert.Empty(diagnostics);
        Assert.Equal(bytes, Sampler([]).ToBytes());

        // 2. The fonts, by pdffonts.
        CheckFontList(Poppler.ListFonts(path));

        // 3. The copy-out.
        CheckCopyOut(path);

        // 4. The read-back.
        var fonts = Qpdf.EmbeddedFonts(path);
        CheckReadBack(fonts);

        // 5. The programs' sizes.
        GeneratedFiles.SaveAs(
            Encoding.UTF8.GetBytes(string.Concat(fonts.Select((font, i) => string.Create(
                CultureInfo.InvariantCulture, $"{i + 1} {font.BaseFont} {font.DrawnCids.Count} {font.Program.Length}\n")))),
            ".programs.txt");
        Assert.True(
            fonts[2].Program.Length < CjkProgramCeiling,
            string.Create(CultureInfo.InvariantCulture, $"The CJK program has {fonts[2].Program.Length} bytes, not under {CjkProgramCeiling}."));

        // 6. Kerning, ligatures, hyphens and fallback.
        CheckKerning(Poppler.Words(path, 1));
        Assert.Equal(
            ["ff", "ffi", "ffl", "fi", "fl"],
            fonts.Take(2).SelectMany(font => font.ToUnicode.Values).Where(text => text.Length > 1).Distinct().Order(StringComparer.Ordinal));
        CheckHyphens(path);
        Assert.All(fonts[2].ToUnicode.Values, text =>
            Assert.True(text.Length == 1 && IsWide(text[0]), $"The CJK font draws '{text}', which isn't one wide character."));

        // 7. veraPDF, after the read-back, so that a program whose widths disagree with /W fails the read-back first.
        VeraPdf.Check(path, "2b");

        // 8. The renders against the approved ones (VR-01).
        Renders.Check(path, "font-sampler", Renderer.Poppler, Renderer.Pdfium);
    }

    [Fact]
    public void TheFontSamplerWithObjectStreamsPassesItsChecks()
    {
        var plainPath = GeneratedFiles.SaveAs(Sampler([]).ToBytes(), "-without.pdf");
        var packed = Sampler([], objectStreams: true).ToBytes();

        ObjectStreamsCheck.Check(plainPath, packed, [Renderer.Poppler, Renderer.Pdfium], "2b");
        Assert.Equal(packed, Sampler([], objectStreams: true).ToBytes());
    }

    // Check 3's normal form keeps a space, or a line break, between a wide character and a Latin one, so a space lost
    // there fails the copy-out (P3.28 review, minor 2).
    [Fact]
    public void CheckThreeKeepsASpaceBetweenAWideCharacterAndALatinOne()
    {
        Assert.Equal("PDF \u4E4B\u4E66", Normalised("PDF \u4E4B\u4E66"));
        Assert.Equal("\u4E66\uFF0C PDF", Normalised("\u4E66\uFF0C\r\nPDF"));
        Assert.NotEqual(Normalised("Noto Serif \u4E3A"), Normalised("Noto Serif\u4E3A"));
    }

    // Between two wide characters, white space is a line break's, which the source doesn't have.
    [Fact]
    public void CheckThreeDropsWhiteSpaceBetweenTwoWideCharacters()
    {
        Assert.Equal("\u4E00\u4E8C\uFF0C\u4E09", Normalised("\u4E00\n\u4E8C\uFF0C \u4E09"));
    }

    // 2. Six fonts in ruling 1's order, each named after a tag, of its type, embedded, a subset and Unicode-mapped. The
    // two subsets of Noto Serif Bold have tags of their own.
    private static void CheckFontList(IReadOnlyList<PdfFontReport> reports)
    {
        Assert.Equal(SampledFonts.Select(font => font.Name), reports.Select(report => Untagged(report.Name)));
        for (var i = 0; i < reports.Count; i++)
        {
            var report = reports[i];
            Assert.Equal(SampledFonts[i].Cff ? "CID Type 0C" : "CID TrueType", report.Type);
            Assert.True(report.Embedded, $"pdffonts reports {report.Name} as not embedded.");
            Assert.True(report.Subset, $"pdffonts reports {report.Name} as not subset.");
            Assert.True(report.Unicode, $"pdffonts reports {report.Name} as not Unicode-mapped.");
        }

        Assert.NotEqual(reports[0].Name, reports[4].Name);
    }

    // 3. Each page's source strings, joined with spaces, are its text in poppler's raw text and in PDFium's, both
    // normalised. Each soft hyphen is a line's: poppler copies it as U+00AD before the line break, and PDFium as U+FFFE.
    private static void CheckCopyOut(string path)
    {
        for (var page = 1; page <= SourceStrings.Length; page++)
        {
            var expected = Normalised(string.Join(' ', SourceStrings[page - 1]));

            var raw = Poppler.ExtractRawText(path, page);
            Assert.True(
                Regex.Count(raw, "\u00AD\r?\n") == raw.Count(c => c == SoftHyphen),
                $"Page {page}'s raw text has a U+00AD that doesn't end a line.");
            Assert.Equal(expected, Normalised(Regex.Replace(raw, "\u00AD\r?\n", "")));

            var copied = Pdfium.Text(path, page);
            Assert.DoesNotContain(SoftHyphen.ToString(), copied, StringComparison.Ordinal);
            Assert.Equal(expected, Normalised(copied.Replace(SoftHyphenMarker.ToString(), "", StringComparison.Ordinal)));
        }
    }

    // 4. Each font, paired by its position with ruling 1's: its names, the CIDs it draws, exactly 1 to N, each with a
    // ToUnicode text, and its program, which fontTools checks glyph by glyph against the source glyphs of those texts.
    private static void CheckReadBack(IReadOnlyList<PdfEmbeddedFont> fonts)
    {
        Assert.Equal(SampledFonts.Select(font => font.Name), fonts.Select(font => Untagged(font.BaseFont)));
        for (var i = 0; i < fonts.Count; i++)
        {
            var (sampled, font) = (SampledFonts[i], fonts[i]);
            (string, string?, string, string?) expected = sampled.Cff
                ? ("CIDFontType0", null, "FontFile3", "CIDFontType0C")
                : ("CIDFontType2", "Identity", "FontFile2", null);
            Assert.Equal(expected, (font.CidFontSubtype, font.CidToGidMap, font.FontFileKey, font.FontFileSubtype));
            Assert.Equal(Enumerable.Range(1, sampled.Cids), font.DrawnCids);
            Assert.Equal(font.DrawnCids, font.ToUnicode.Keys.Order());

            ushort[] glyphs = [0, .. FontTools.SourceGlyphs(sampled.Source, sampled.Face, [.. font.DrawnCids.Select(cid => font.ToUnicode[cid])])];
            if (sampled.Cff)
            {
                Assert.Equal((sampled.Cids + 1, sampled.FontDicts), FontTools.CheckCidProgram(sampled.Source, font.Program, glyphs, sampled.Face));
            }
            else
            {
                var saved = GeneratedFiles.SaveAs(font.Program, $".{sampled.Name}.ttf", name: nameof(TheFontSamplerPassesItsChecks));
                var all = FontTools.WithComponents(sampled.Source, sampled.Face, font.Program, glyphs);
                Assert.Equal(sampled.Cids + 1 + sampled.Components, all.Count);
                Assert.Equal(all.Count, FontTools.CheckSubset(sampled.Source, saved, all, sampled.Face));
            }
        }
    }

    // 6. On page 1's four lines that start with AVATAR, each of KernWords is narrower on a kerned line, the first and the
    // third, than on the plain line after it, by its kerning in that weight.
    private static void CheckKerning(IReadOnlyList<PdfWord> words)
    {
        var lines = Lines(words).Where(line => line[0].Text == "AVATAR").ToList();
        Assert.Equal(4, lines.Count);
        var names = KernWords.Split(' ');
        foreach (var (kerned, plain, kerning, weight) in new[] { (lines[0], lines[1], RegularKerning, "regular"), (lines[2], lines[3], BoldKerning, "bold") })
        {
            Assert.Equal(names, kerned.Take(names.Length).Select(word => word.Text));
            Assert.Equal(names, plain.Select(word => word.Text));
            for (var w = 0; w < names.Length; w++)
            {
                var difference = Width(kerned[w]) - Width(plain[w]);
                Assert.True(
                    Math.Abs(difference - kerning[w]) <= KernTolerance,
                    string.Create(CultureInfo.InvariantCulture, $"{names[w]}, {weight}: kerned minus plain is {difference:F3} pt, not {kerning[w]:F2}."));
            }
        }
    }

    // 6. Each page's raw text splits Splits' words at a line's end, and no others.
    private static void CheckHyphens(string path)
    {
        for (var page = 1; page <= Splits.Length; page++)
        {
            var raw = Poppler.ExtractRawText(path, page);
            Assert.Equal(
                Splits[page - 1],
                Regex.Matches(raw, "(\\w+)\u00AD\r?\n(\\w+)").Select(match => $"{match.Groups[1].Value}|{match.Groups[2].Value}"));
        }
    }

    // Check 3's normal form: each run of white space one space, the ends trimmed, and no space between two wide
    // characters, since a line break between two ideographs copies as white space that the source doesn't have. A space
    // between a wide character and a Latin one stays, so a space lost there fails (P3.28 review, minor 2): poppler and
    // PDFium copy the source's spaces there, and no line of the sampler breaks between the two where the source has none.
    private static string Normalised(string text)
    {
        var squeezed = Regex.Replace(text, @"\s+", " ").Trim();
        var kept = new StringBuilder(squeezed.Length);
        for (var i = 0; i < squeezed.Length; i++)
        {
            if (squeezed[i] != ' ' || !(IsWide(squeezed[i - 1]) && IsWide(squeezed[i + 1])))
            {
                kept.Append(squeezed[i]);
            }
        }

        return kept.ToString();
    }

    // A character from U+3000 to U+9FFF, or from U+FF00 to U+FFEF.
    private static bool IsWide(char c) => c is (>= '\u3000' and <= '\u9FFF') or (>= '\uFF00' and <= '\uFFEF');

    // A font's name after its subset tag of six capitals and +.
    private static string Untagged(string name)
    {
        Assert.Matches("^[A-Z]{6}\\+", name);
        return name[7..];
    }

    private static double Width(PdfWord word) => word.XMax - word.XMin;

    // The words in lines: a word whose bottom is within a point of the word before it's is on its line.
    private static List<PdfWord[]> Lines(IReadOnlyList<PdfWord> words)
    {
        var lines = new List<PdfWord[]>();
        var line = new List<PdfWord>();
        foreach (var word in words)
        {
            if (line.Count > 0 && Math.Abs(word.YMax - line[^1].YMax) > 1)
            {
                lines.Add([.. line]);
                line.Clear();
            }

            line.Add(word);
        }

        if (line.Count > 0)
        {
            lines.Add([.. line]);
        }

        return lines;
    }

    private static Document Sampler(List<Diagnostic> diagnostics, bool objectStreams = false) => Document.Create(document =>
    {
        document.Settings(settings => settings
            .Fonts(Fonts).Hyphenation(Patterns).Deterministic().ObjectStreams(objectStreams).Conformance(PdfConformance.PdfA2b).OnDiagnostic(diagnostics.Add));
        document.Metadata(metadata => metadata.Language("en-GB").Title("Font sampler"));
        document.Page(page =>
        {
            page.Size(PageSize.A5);
            page.Margin(36);
            page.DefaultTextStyle(style => style.FontFamily("Noto Serif").FontSize(10).LineHeight(1.25).FontColor(Ink));
            page.Footer().AlignCenter().Text(text =>
            {
                text.Span("Font sampler, page ");
                text.PageNumber();
            });
            page.Content().Column(column =>
            {
                column.Spacing(8);
                column.Item().Text(Title).FontSize(20).Bold();
                column.Item().Text(Intro);

                Heading(column, NameKeyed);
                column.Item().DefaultTextStyle(style => style.Language("de-DE")).Text(text => text.Justify().Span(German));
                column.Item().DefaultTextStyle(style => style.Language("de-DE")).Text(text => text.Justify().Span(GermanBold).Bold());
                column.Item().Text(text =>
                {
                    text.Span(KernLine);
                    text.Span("\n" + KernWords).Kerning(false);
                    text.Span("\n" + KernLine).Bold();
                    text.Span("\n" + KernWords).Bold().Kerning(false);
                });

                // Noto Serif comes first: the cut CJK font has ASCII too, so first, it would draw the Latin words, and
                // nothing would fall back.
                Heading(column, CidKeyed);
                column.Item().DefaultTextStyle(style => style.FontFamily("Noto Serif", "Noto Sans CJK SC").Language("zh-CN")).Text(Chinese);
                column.Item().PageBreak();

                // Bold, because each family has only its bold face.
                Heading(column, FromCollections);
                column.Item().Text(text =>
                {
                    text.Span(DejaVuLabel).FontFamily("DejaVu Sans TTC").Bold();
                    text.Span(Collection).FontFamily("DejaVu Sans TTC").Bold();
                });
                column.Item().Text(text =>
                {
                    text.Span(NotoLabel).FontFamily("Noto Serif OTC").Bold();
                    text.Span(Collection).FontFamily("Noto Serif OTC").Bold();
                });

                Heading(column, SideBySide);
                column.Item().Row(row =>
                {
                    row.Spacing(14);
                    row.Flex().Column(side =>
                    {
                        side.Spacing(4);
                        side.Item().Text(CffLabel).FontSize(9).FontColor(Accent).Bold();
                        side.Item().DefaultTextStyle(style => style.Language("de-DE")).Text(text => text.Justify().Span(Same));
                    });
                    row.Flex().Column(side =>
                    {
                        side.Spacing(4);
                        side.Item().Text(TrueTypeLabel).FontSize(9).FontColor(Accent).Bold();
                        side.Item().DefaultTextStyle(style => style.FontFamily("Noto Sans").Language("de-DE")).Text(text => text.Justify().Span(Same));
                    });
                });
            });
        });
    });

    private static void Heading(ColumnBuilder column, string title) =>
        column.Item().PaddingTop(4).Text(title).FontSize(12).Bold().FontColor(Accent);

    // A font of ruling 1's table: its name after the tag, whether its outlines are CFF, its source and the face, the CIDs
    // it draws, and its program's Font DICTs, for a CFF font, or its subset's component glyphs, for a TrueType font.
    private sealed record SampledFont(string Name, bool Cff, string Source, int Face, int Cids, int FontDicts, int Components);
}
