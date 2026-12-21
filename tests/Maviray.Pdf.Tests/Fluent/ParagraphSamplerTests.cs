using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Invoice;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// The paragraph sampler of RG-02 (P3 hyphenation, paragraphs and spans spec; P3.16 plan, rulings 1 to 3), in Noto Sans at
// 11 pt with a line height of 1.25, on A5 pages with margins of 36, as PDF/A-2b.
// - Pages 1 and 2 set a specimen paragraph, justified in a column 220 pt wide, in each of the five sets of patterns the
//   patterns package holds: German, British and American English, Russian and Turkish.
// - Page 3 sets paragraphs with a first-line indent and paragraph spacing, a text cut by a line limit, and inline
//   elements: an image on the baseline, a framed box in the middle, a logo at the top, and a framed number that starts a
//   line.
// - Page 4 sets a subscript, a superscript, a background across a line break, and every line style as an underline and as
//   a strikethrough.
// Every hyphen is checked against a reference hyphenator that shares nothing with the library's.
public sealed class ParagraphSamplerTests
{
    private const double FontSize = 11;
    private const double Left = 36;
    private const double TextWidth = 419.5276 - (2 * Left);
    private const double SpecimenLeft = Left + 84 + 12;
    private const double SpecimenWidth = 220;
    private const double Tolerance = 0.5;

    // The logo, 3 to 1, is 20 pt high: taller than its line, 13.75, so the line deepens below its baseline to hold it.
    private const double LogoWidth = 60;

    // Noto Sans, in ems: the descent, the hyphen's and the space's advances, a and n's together, and the x-height. A line
    // of 11 pt at a line height of 1.25 has its top 1.013 em above its baseline: the ascent, 1.069, less half of the
    // ascent and descent's excess over the line height, (1.362 - 1.25) / 2 (FontLineMetrics.Extent).
    private const double Descent = 0.293;
    private const double Hyphen = 0.322;
    private const double Space = 0.26;
    private const double An = 1.179;
    private const double XHeight = 0.536;
    private const double LineTop = 1.013;

    private const char SoftHyphen = '\u00AD';
    private const char Ellipsis = '\u2026';
    private const char SoftHyphenMarker = '\uFFFE';

    private const string German =
        "Die Lieferbedingungen gelten f\u00FCr alle Bestellungen, die \u00FCber unsere Internetseite oder telefonisch aufgegeben werden. " +
        "Rechnungsempf\u00E4nger ist grunds\u00E4tzlich der Auftraggeber; " +
        "andere Rechnungs\u00ADanschriften m\u00FCssen bei der Bestellung angegeben werden. " +
        "Die Zahlungsbedingungen sehen eine Frist von drei\u00DFig Tagen vor. " +
        "Bei \u00DCberschreitung der Zahlungsfrist berechnen wir Verzugszinsen in gesetzlicher H\u00F6he. " +
        "Gew\u00E4hrleistungsanspr\u00FCche verj\u00E4hren nach den gesetzlichen Bestimmungen.";
    private const string British =
        "The organisation of a document begins with its paragraphs. " +
        "Each paragraph is justified, so the spaces between its words stay even, and the hyphenation patterns decide where a long word may be divided. " +
        "Characteristically, British spelling favours forms such as colour, behaviour and organisation, and the patterns for British English follow conventions that differ noticeably from the American ones.";
    private const string AmericanBefore =
        "An American paragraph demonstrates the patterns for American English, which divide words such as organization, characterization and responsibility by American conventions. " +
        "The technical term ";
    private const string AmericanKept = "internationalization";
    private const string AmericanAfter =
        " is kept whole on purpose, so it moves to the next line instead of being divided. " +
        "Everything else in this paragraph hyphenates automatically whenever a word doesn't fit.";
    private const string Russian =
        "\u041D\u0430\u0441\u0442\u043E\u044F\u0449\u0438\u0435 \u0443\u0441\u043B\u043E\u0432\u0438\u044F \u043F\u043E\u0441\u0442\u0430\u0432\u043A\u0438 \u0440\u0430\u0441\u043F\u0440\u043E\u0441\u0442\u0440\u0430\u043D\u044F\u044E\u0442\u0441\u044F \u043D\u0430 \u0432\u0441\u0435 \u0437\u0430\u043A\u0430\u0437\u044B, \u043E\u0444\u043E\u0440\u043C\u043B\u0435\u043D\u043D\u044B\u0435 \u0447\u0435\u0440\u0435\u0437 \u0438\u043D\u0442\u0435\u0440\u043D\u0435\u0442-\u043C\u0430\u0433\u0430\u0437\u0438\u043D \u0438\u043B\u0438 \u043F\u043E \u0442\u0435\u043B\u0435\u0444\u043E\u043D\u0443. " +
        "\u041F\u043E\u043B\u0443\u0447\u0430\u0442\u0435\u043B\u0435\u043C \u0441\u0447\u0451\u0442\u0430 \u044F\u0432\u043B\u044F\u0435\u0442\u0441\u044F \u0437\u0430\u043A\u0430\u0437\u0447\u0438\u043A; " +
        "\u0434\u0440\u0443\u0433\u043E\u0439 \u0430\u0434\u0440\u0435\u0441 \u0434\u043B\u044F \u0432\u044B\u0441\u0442\u0430\u0432\u043B\u0435\u043D\u0438\u044F \u0441\u0447\u0451\u0442\u0430 \u043D\u0435\u043E\u0431\u0445\u043E\u0434\u0438\u043C\u043E \u0443\u043A\u0430\u0437\u0430\u0442\u044C \u043F\u0440\u0438 \u043E\u0444\u043E\u0440\u043C\u043B\u0435\u043D\u0438\u0438 \u0437\u0430\u043A\u0430\u0437\u0430. " +
        "\u0421\u0440\u043E\u043A \u043E\u043F\u043B\u0430\u0442\u044B \u0441\u043E\u0441\u0442\u0430\u0432\u043B\u044F\u0435\u0442 \u0442\u0440\u0438\u0434\u0446\u0430\u0442\u044C \u043A\u0430\u043B\u0435\u043D\u0434\u0430\u0440\u043D\u044B\u0445 \u0434\u043D\u0435\u0439. " +
        "\u041F\u0440\u0438 \u043D\u0430\u0440\u0443\u0448\u0435\u043D\u0438\u0438 \u0441\u0440\u043E\u043A\u043E\u0432 \u043E\u043F\u043B\u0430\u0442\u044B \u043D\u0430\u0447\u0438\u0441\u043B\u044F\u044E\u0442\u0441\u044F \u043F\u0440\u043E\u0446\u0435\u043D\u0442\u044B \u0432 \u0443\u0441\u0442\u0430\u043D\u043E\u0432\u043B\u0435\u043D\u043D\u043E\u043C \u0437\u0430\u043A\u043E\u043D\u043E\u043C \u0440\u0430\u0437\u043C\u0435\u0440\u0435.";
    private const string Turkish =
        "Teslimat ko\u015Fullar\u0131, internet sitemiz veya telefon arac\u0131l\u0131\u011F\u0131yla verilen b\u00FCt\u00FCn sipari\u015Fler i\u00E7in ge\u00E7erlidir. " +
        "Fatura al\u0131c\u0131s\u0131 kural olarak sipari\u015Fi veren ki\u015Fidir; " +
        "farkl\u0131 fatura adresleri sipari\u015F s\u0131ras\u0131nda belirtilmelidir. " +
        "\u00D6deme ko\u015Fullar\u0131 otuz g\u00FCnl\u00FCk bir s\u00FCre \u00F6ng\u00F6r\u00FCr. " +
        "I\u015F\u0131kland\u0131rma \u00FCr\u00FCnlerinde garanti s\u00FCresi iki y\u0131ld\u0131r. " +
        "\u0130stanbul'daki depomuzdan yap\u0131lan g\u00F6nderimler ertesi g\u00FCn teslim edilir.";

    private const string Paragraphs =
        "Paragraphs inside one text are separated by line feeds. Each starts with a first-line indent, and a little space sets it apart from the paragraph before, while the lines inside a paragraph keep their ordinary distance.\n" +
        "A line separator breaks a line without ending its paragraph, as in an address:\u2028Maviray Example Ltd\u2028221 Sample Street, London\u2028The lines after it are not indented, and no space is added between them.\n" +
        "The third paragraph closes the text. Its last line is not justified, since the last line of every paragraph is left as it falls.";

    private const string Limited =
        "This text is longer than the three lines it is allowed to take, so the line limit cuts it, ending its last kept line with an ellipsis. " +
        "None of the words after the cut are drawn: " +
        "not this sentence, nor the ones that follow it, which explain once more that the limit counts lines over the whole text.";

    private const string ImageBefore = "An image stands on the baseline ";
    private const string BoxBefore = " here, a framed box ";
    private const string Box = "sits";
    private const string LogoBefore = " on the middle of the line, and a logo hangs from its top ";
    private const string LogoAfter = " so the line grows below it.";
    private const string NumberBefore = "A framed number starts this text's second line, since its first is full:";
    private const string Number = "1";
    private const string NumberAfter = " the first item, set like a word.";

    private const string Chemistry = "Sulphuric acid is H";
    private const string Volume = ", a tank holds 10 m";
    private const string Footnote = " of water, and a footnote mark follows this sentence.";
    private const string Background = "A background follows this span from the end of one line onto the start of the next one.";

    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();
    private static readonly HyphenationRegistry Patterns = new HyphenationRegistry().RegisterDefaultPatterns();
    private static readonly Color Red = Color.FromHex("#C00000");
    private static readonly Color Yellow = Color.FromHex("#FFF2A8");

    // The specimens in order, with the patterns file and its minimums, and the words their lines split, at |, each after the
    // word before it on its line.
    private static readonly Specimen[] Specimens =
    [
        new("Deutsch", "de-DE", German, "hyph-de-1996.tex", 2, 2,
            [
                "alle Be|stellungen", "andere Rechnungs|anschriften", "Bestellung an|gegeben", "Die Zahlungsbedingun|gen",
                "in gesetzli|cher", "gesetzlichen Bestim|mungen",
            ]),
        new("English (UK)", "en-GB", British, "hyph-en-gb.tex", 2, 3, ["is jus|tified", "and or|ganisation", "differ no|ticeably"]),
        new("English (US)", "en-US", AmericanBefore + AmericanKept + AmericanAfter, "hyph-en-us.tex", 2, 3,
            ["which di|vide", "organization, charac|terization", "on pur|pose"]),
        new("\u0420\u0443\u0441\u0441\u043A\u0438\u0439", "ru-RU", Russian, "hyph-ru.tex", 2, 2,
            [
                "\u043F\u043E\u0441\u0442\u0430\u0432\u043A\u0438 \u0440\u0430\u0441\u043F\u0440\u043E|\u0441\u0442\u0440\u0430\u043D\u044F\u044E\u0442\u0441\u044F", "\u0437\u0430\u043A\u0430\u0437\u044B, \u043E\u0444\u043E\u0440\u043C\u043B\u0435\u043D|\u043D\u044B\u0435", "\u043F\u043E \u0442\u0435|\u043B\u0435\u0444\u043E\u043D\u0443", "\u044F\u0432\u043B\u044F\u0435\u0442\u0441\u044F \u0437\u0430|\u043A\u0430\u0437\u0447\u0438\u043A",
                "\u043F\u0440\u0438 \u043E\u0444\u043E\u0440\u043C\u043B\u0435|\u043D\u0438\u0438", "\u041F\u0440\u0438 \u043D\u0430\u0440\u0443|\u0448\u0435\u043D\u0438\u0438", "\u043D\u0430\u0447\u0438\u0441\u043B\u044F\u044E\u0442\u0441\u044F \u043F\u0440\u043E|\u0446\u0435\u043D\u0442\u044B", "\u0437\u0430\u043A\u043E\u043D\u043E\u043C \u0440\u0430\u0437\u043C\u0435|\u0440\u0435",
            ]),
        new("T\u00FCrk\u00E7e", "tr-TR", Turkish, "hyph-tr.tex", 2, 2,
            ["veya te|lefon", "olarak si|pari\u015Fi", "\u00D6deme ko|\u015Fullar\u0131", "\u00F6ng\u00F6r\u00FCr. I\u015F\u0131k|land\u0131rma", "iki y\u0131l|d\u0131r"]),
    ];

    private static readonly int SplitCount = Specimens.Sum(specimen => specimen.Splits.Length);

    [Fact]
    public void TheParagraphSamplerPassesItsChecks()
    {
        var diagnostics = new List<Diagnostic>();
        var bytes = Sampler(diagnostics).ToBytes();
        var path = GeneratedFiles.Save(bytes);

        // The split words, each after the word before it, split at |, one to a line, for the viewer check's copy test. Each
        // occurs once in pages 1 and 2's text, so a copy holds it whole only where the viewer joined the split word's halves.
        var lines = Specimens.SelectMany(specimen => specimen.Splits).ToList();
        var source = string.Join(' ', SourceWords(1).Concat(SourceWords(2)));
        foreach (var line in lines)
        {
            var whole = line.Replace("|", "", StringComparison.Ordinal);
            Assert.True(Regex.Count(source, Regex.Escape(whole)) == 1, $"'{whole}' isn't once in pages 1 and 2's text.");
        }

        GeneratedFiles.SaveAs(Encoding.UTF8.GetBytes(string.Concat(lines.Select(line => line + "\n"))), ".txt");

        // 1. The file.
        Qpdf.Check(path);
        VeraPdf.Check(path, "2b");
        Assert.Equal("4", Poppler.Info(path)["Pages"]);
        Assert.Empty(diagnostics);
        Assert.Equal(bytes, Sampler([]).ToBytes());

        CheckCopyOut(path);
        var words = Enumerable.Range(1, 4).Select(page => Poppler.Words(path, page)).ToArray();
        CheckHyphenation(words[0], words[1]);
        var pageThree = Lines(words[2]);
        CheckParagraphs(Section(pageThree, "Paragraphs", "A line limit"));
        CheckLineLimit(Section(pageThree, "A line limit", "Inline elements"));
        CheckInlineElements(Pdfium.Objects(path, 3), words[2]);

        // 7. Its renders against the approved ones (VR-01).
        Renders.Check(path, "paragraph-sampler", Renderer.Poppler, Renderer.Pdfium);
    }

    [Fact]
    public void TheParagraphSamplerWithObjectStreamsPassesItsChecks()
    {
        var plainPath = GeneratedFiles.SaveAs(Sampler([]).ToBytes(), "-without.pdf");
        var packed = Sampler([], objectStreams: true).ToBytes();

        ObjectStreamsCheck.Check(plainPath, packed, [Renderer.Poppler, Renderer.Pdfium], "2b");
        Assert.Equal(packed, Sampler([], objectStreams: true).ToBytes());
    }

    // 2. Every word of the source but the cut text's copies out whole, in poppler's raw text and in PDFium's, on its page.
    // Each hyphen that ends a line is the soft hyphen, which poppler copies as U+00AD and PDFium as U+FFFE.
    private static void CheckCopyOut(string path)
    {
        var (softHyphens, markers) = (0, 0);
        for (var page = 1; page <= 4; page++)
        {
            var raw = Poppler.ExtractRawText(path, page);
            var atLineEnds = Regex.Count(raw, "\u00AD\r?\n");
            Assert.True(atLineEnds == raw.Count(c => c == SoftHyphen), $"Page {page}'s raw text has a U+00AD that doesn't end a line.");
            softHyphens += atLineEnds;
            AssertHolds(SourceWords(page), Regex.Replace(raw, "\u00AD\r?\n", ""), $"poppler's raw text of page {page}");

            var copied = Pdfium.Text(path, page);
            Assert.DoesNotContain(SoftHyphen.ToString(), copied, StringComparison.Ordinal);
            markers += copied.Count(c => c == SoftHyphenMarker);
            AssertHolds(SourceWords(page), copied.Replace(SoftHyphenMarker.ToString(), "", StringComparison.Ordinal), $"PDFium's text of page {page}");
        }

        Assert.Equal(SplitCount, softHyphens);
        Assert.Equal(SplitCount, markers);
    }

    // 3. Each specimen splits the words of its table, each at a point of the reference's patterns or at the source's soft
    // hyphen, and each too wide to fit whole.
    private static void CheckHyphenation(IReadOnlyList<PdfWord> pageOne, IReadOnlyList<PdfWord> pageTwo)
    {
        var specimens = SpecimenLines(pageOne).Concat(SpecimenLines(pageTwo)).ToList();
        Assert.Equal(Specimens.Select(specimen => specimen.Name.Split(' ')[0]), specimens.Select(specimen => specimen.Label));

        for (var s = 0; s < Specimens.Length; s++)
        {
            var specimen = Specimens[s];
            var lines = specimens[s].Lines;
            var culture = CultureInfo.GetCultureInfo(specimen.Tag);
            var reference = LiangReference.Read(specimen.File, specimen.LeftMin, specimen.RightMin);
            var splits = new List<string>();
            for (var i = 0; i < lines.Count; i++)
            {
                var last = lines[i][^1];
                if (!last.Text.EndsWith(SoftHyphen))
                {
                    continue;
                }

                var before = last.Text[..^1];
                var next = lines[i + 1][0];
                var after = new string([.. next.Text.TakeWhile(char.IsLetter)]);
                var word = before + after;
                splits.Add(lines[i][^2].Text + " " + before + "|" + after);

                var authored = specimen.Text
                    .Split(' ')
                    .Select(source => new string([.. source.Where(c => char.IsLetter(c) || c == SoftHyphen)]))
                    .FirstOrDefault(source => source.Contains(SoftHyphen, StringComparison.Ordinal) && source.Replace(SoftHyphen.ToString(), "", StringComparison.Ordinal) == word);
                if (authored is not null)
                {
                    Assert.True(authored.IndexOf(SoftHyphen, StringComparison.Ordinal) == before.Length, $"{before}|{after} isn't split at its soft hyphen, {authored}.");
                }
                else
                {
                    Assert.True(reference.Points(word, culture).Contains(before.Length), $"{before}|{after} isn't a point of {specimen.File}.");
                }

                // Whole, the word wouldn't have fit: the line's words, the next line's first in place of the hyphen.
                var whole = NaturalWidth(lines[i]) - (Hyphen * FontSize) + Width(next);
                Assert.True(
                    whole > SpecimenWidth,
                    string.Create(CultureInfo.InvariantCulture, $"{word} would have fit whole on its line, at {whole} pt."));

                // The author's soft hyphen decides where the patterns would allow a later point that fits (HY-01).
                if (before == "Rechnungs")
                {
                    Assert.True(
                        reference.Points(word, culture).Contains(before.Length + 2),
                        $"Rechnungsan isn't a point of {specimen.File}, so the soft hyphen decides nothing there.");
                    var later = NaturalWidth(lines[i]) + (An * FontSize);
                    Assert.True(
                        later <= SpecimenWidth,
                        string.Create(CultureInfo.InvariantCulture, $"Rechnungsan and its hyphen wouldn't have fit, at {later} pt."));
                }
            }

            Assert.Equal(specimen.Splits, splits);
        }

        // The span kept whole moves to the next line instead.
        Assert.Contains(specimens[2].Lines, line => line[0].Text == AmericanKept);
    }

    // 4. Each paragraph's first line is indented, and its baseline is the paragraph spacing further down; the lines after a
    // line separator are neither.
    private static void CheckParagraphs(List<PdfWord[]> lines)
    {
        string[] starts = ["Paragraphs inside", "A line", "The third"];
        Assert.Equal(starts.Length, lines.Count(line => starts.Contains(FirstTwo(line))));
        for (var i = 0; i < lines.Count; i++)
        {
            var first = starts.Contains(FirstTwo(lines[i]));
            var indent = first ? 18 : 0;
            AssertNear(Left + indent, lines[i][0].XMin, $"the left of '{FirstTwo(lines[i])}'");
            if (i > 0)
            {
                var pitch = Baseline(lines[i][0]) - Baseline(lines[i - 1][0]);
                AssertNear((1.25 * FontSize) + (first ? 6 : 0), pitch, $"the distance to '{FirstTwo(lines[i])}'", 0.05);
            }
        }
    }

    // 5. The line limit keeps three lines, the last ending in an ellipsis inside the word ones, and doesn't stretch it.
    private static void CheckLineLimit(List<PdfWord[]> lines)
    {
        Assert.Equal(3, lines.Count);
        var last = lines[^1];
        Assert.EndsWith(Ellipsis.ToString(), last[^1].Text, StringComparison.Ordinal);

        var kept = string.Join(' ', lines.SelectMany(line => line).Select(word => word.Text))[..^1];
        Assert.StartsWith(kept, Limited, StringComparison.Ordinal);
        Assert.EndsWith("nor the one", kept, StringComparison.Ordinal);

        AssertNear(NaturalWidth(last), last[^1].XMax - last[0].XMin, "the last line's width");
        Assert.True(last[^1].XMax <= Left + TextWidth, "The last line runs past the text's width.");
    }

    // 6. Each inline element sits where its alignment puts it, from PDFium's page objects and poppler's baselines.
    private static void CheckInlineElements(IReadOnlyList<PdfPageObject> objects, IReadOnlyList<PdfWord> words)
    {
        var pageHeight = PageSize.A5.Height;
        var images = objects.Where(item => item.Kind == "image").ToList();
        var paths = objects.Where(item => item.Kind == "path").ToList();
        Assert.Equal(2, images.Count);
        Assert.Equal(8, paths.Count);

        PdfWord Word(string text) => Assert.Single(words, word => word.Text == text);
        double Up(double fromTop) => pageHeight - fromTop;

        // The union of the paths within 4 pt of the word they frame.
        (double Left, double Bottom, double Right, double Top) Frame(PdfWord word)
        {
            var near = paths.Where(item => item.Right >= word.XMin - 4 && item.Left <= word.XMax + 4 && item.Top >= Up(word.YMax) - 4 && item.Bottom <= Up(word.YMin) + 4).ToList();
            Assert.NotEmpty(near);
            return (near.Min(item => item.Left), near.Min(item => item.Bottom), near.Max(item => item.Right), near.Max(item => item.Top));
        }

        var image = Assert.Single(images, item => Math.Abs(item.Right - item.Left - 16) < 0.01);
        AssertNear(Up(Baseline(Word("baseline"))), image.Bottom, "the image's bottom");

        var box = Frame(Word(Box));
        AssertNear(Up(Baseline(Word("box"))) + (XHeight * FontSize / 2), (box.Bottom + box.Top) / 2, "the framed box's middle");

        var logo = Assert.Single(images, item => Math.Abs(item.Right - item.Left - LogoWidth) < 0.01);
        AssertNear(Up(Baseline(Word("top"))) + (LineTop * FontSize), logo.Top, "the logo's top");

        // The framed box reaches further below its baseline than the text does, so it sets its line's depth, and the next
        // line, the logo's, starts at the box's bottom (IE-01).
        AssertNear(box.Bottom, logo.Top, "the top of the line after the framed box's");

        // The logo reaches below its line's own depth, (1.25 - 1.013) em, so the line deepens to hold it, and the next
        // line's top is the logo's bottom (IE-01).
        Assert.True(
            logo.Bottom < Up(Baseline(Word("top"))) - ((1.25 - LineTop) * FontSize) - Tolerance,
            string.Create(CultureInfo.InvariantCulture, $"The logo's bottom, at {logo.Bottom}, doesn't reach below its line."));
        AssertNear(logo.Bottom, Up(Baseline(Word("grows"))) + (LineTop * FontSize), "the top of the line after the logo's");

        var numberWord = Word(Number);
        var number = Frame(numberWord);
        var following = words[words.ToList().IndexOf(numberWord) + 1];
        Assert.Equal("the", following.Text);
        AssertNear(Left, number.Left, "the framed number's left");
        AssertNear(Up(Baseline(following)), number.Bottom, "the framed number's bottom");
    }

    // The specimens on a page: each label's first word, and the lines of its paragraph, from the label's top to the next
    // label's or to the page's end.
    private static IEnumerable<(string Label, List<PdfWord[]> Lines)> SpecimenLines(IReadOnlyList<PdfWord> words)
    {
        var names = Specimens.Select(specimen => specimen.Name.Split(' ')[0]).ToHashSet(StringComparer.Ordinal);
        var labels = words.Where(word => word.XMin < SpecimenLeft - Tolerance && names.Contains(word.Text)).OrderBy(word => word.YMin).ToList();
        for (var i = 0; i < labels.Count; i++)
        {
            var bottom = i + 1 < labels.Count ? labels[i + 1].YMin - 1 : double.MaxValue;
            var text = words.Where(word => word.XMin >= SpecimenLeft - Tolerance && word.YMin >= labels[i].YMin - 1 && word.YMin < bottom).ToList();
            yield return (labels[i].Text, Lines(text));
        }
    }

    // The source's words on a page, the cut text's left out: each text's spans joined, an inline element as a space with
    // its own text apart, the soft hyphen removed, split at spaces, line feeds and U+2028.
    private static List<string> SourceWords(int page)
    {
        string[] texts = page switch
        {
            1 => ["Paragraph sampler", "Hyphenation", .. Specimens[..2].SelectMany(Label)],
            2 => [.. Specimens[2..].SelectMany(Label)],
            3 =>
            [
                "Paragraphs", Paragraphs, "A line limit", "Inline elements",
                $"{ImageBefore} {BoxBefore} {Box} {LogoBefore} {LogoAfter}",
                $"{NumberBefore} {Number} {NumberAfter}",
            ],
            _ => ["Spans", $"{Chemistry}2SO4{Volume}3{Footnote}1 {Background}", LineStyles()],
        };

        return [.. texts.SelectMany(text => text.Replace(SoftHyphen.ToString(), "", StringComparison.Ordinal).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))];
    }

    private static string[] Label(Specimen specimen) => [specimen.Name, specimen.Tag, specimen.Text];

    // Every source word is among the copied text's words, counted with its repeats.
    private static void AssertHolds(List<string> source, string copied, string what)
    {
        var have = copied.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).GroupBy(word => word, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        var missing = source.GroupBy(word => word, StringComparer.Ordinal)
            .Where(group => have.GetValueOrDefault(group.Key) < group.Count())
            .Select(group => group.Key)
            .ToList();
        Assert.True(missing.Count == 0, $"{what} misses {string.Join(", ", missing)}.");
    }

    private static string LineStyles()
    {
        var names = Enum.GetValues<TextLineStyle>().Select(style => style.ToString().ToLowerInvariant()).ToList();
        return $"Underlines: {string.Join(' ', names)}. Strikethroughs: {string.Join(' ', names)}.";
    }

    // The lines between two headings, each a line of its own.
    private static List<PdfWord[]> Section(List<PdfWord[]> lines, string heading, string next)
    {
        var start = lines.FindIndex(line => Text(line) == heading);
        var end = lines.FindIndex(line => Text(line) == next);
        Assert.True(start >= 0 && end > start, $"The page has no section between {heading} and {next}.");
        return lines[(start + 1)..end];
    }

    // A line's width set naturally: its words and a space between each two.
    private static double NaturalWidth(PdfWord[] line) => line.Sum(Width) + (Space * FontSize * (line.Length - 1));

    private static double Width(PdfWord word) => word.XMax - word.XMin;

    // A word's baseline, from the page's top: its box's bottom less the descent.
    private static double Baseline(PdfWord word) => word.YMax - (Descent * FontSize);

    private static string Text(PdfWord[] line) => string.Join(' ', line.Select(word => word.Text));

    private static string FirstTwo(PdfWord[] line) => string.Join(' ', line.Take(2).Select(word => word.Text));

    private static void AssertNear(double expected, double actual, string what, double tolerance = Tolerance) =>
        Assert.True(
            Math.Abs(expected - actual) <= tolerance,
            string.Create(CultureInfo.InvariantCulture, $"{what} is at {actual}, where it should be at {expected}."));

    /// <summary>A page's words in lines, from the top, each from the left.</summary>
    private static List<PdfWord[]> Lines(IReadOnlyList<PdfWord> words) =>
        [.. words.GroupBy(word => Math.Round(word.YMin, 1)).OrderBy(line => line.Key).Select(line => line.OrderBy(word => word.XMin).ToArray())];

    /// <summary>The sampler. Its diagnostics are added to <paramref name="diagnostics"/>.</summary>
    private static Document Sampler(List<Diagnostic> diagnostics, bool objectStreams = false) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Hyphenation(Patterns).Deterministic().ObjectStreams(objectStreams).Conformance(PdfConformance.PdfA2b).OnDiagnostic(diagnostics.Add));
        document.Metadata(metadata => metadata.Language("en-GB").Title("Paragraph sampler"));
        document.Page(page =>
        {
            page.Size(PageSize.A5);
            page.Margin(Left);
            page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(FontSize).LineHeight(1.25));
            page.Content().Column(column =>
            {
                column.Spacing(8);
                column.Item().Text("Paragraph sampler").FontSize(20).Bold();
                Heading(column, "Hyphenation");
                AddSpecimen(column, Specimens[0], text => text.Span(German));
                AddSpecimen(column, Specimens[1], text => text.Span(British));
                column.Item().PageBreak();
                AddSpecimen(column, Specimens[2], text =>
                {
                    text.Span(AmericanBefore);
                    text.Span(AmericanKept).Hyphenate(false);
                    text.Span(AmericanAfter);
                });
                AddSpecimen(column, Specimens[3], text => text.Span(Russian));
                AddSpecimen(column, Specimens[4], text => text.Span(Turkish));

                column.Item().PageBreak();
                Heading(column, "Paragraphs");
                column.Item().Text(text => text.Justify().ParagraphSpacing(6).FirstLineIndent(18).Span(Paragraphs));
                Heading(column, "A line limit");
                column.Item().Text(text => text.Justify().MaxLines(3).Span(Limited));

                // No line around an element hyphenates, so each element stays where the checks look for it.
                Heading(column, "Inline elements");
                column.Item().DefaultTextStyle(style => style.Hyphenate(false)).Text(text =>
                {
                    text.Span(ImageBefore);
                    text.Inline().Width(16).Height(16).Image(TestImages.Bytes("rgb.jpg"), ImageFit.Stretch);
                    text.Span(BoxBefore);
                    text.Inline(InlineAlignment.Middle).Border(0.75, Red).Padding(2).Text(Box).FontSize(8);
                    text.Span(LogoBefore);
                    text.Inline(InlineAlignment.Top).Width(LogoWidth).Image(InvoiceLogo.Png());
                    text.Span(LogoAfter);
                });
                column.Item().DefaultTextStyle(style => style.Hyphenate(false)).Text(text =>
                {
                    text.Span(NumberBefore);
                    text.Span(" ");
                    text.Inline().Border(0.75, Red).Padding(2).Text(Number).FontSize(9);
                    text.Span(NumberAfter);
                });

                // A space follows each superscript: poppler and PDFium start a new line after one when the text after it
                // sits lower, so punctuation there would copy out apart (P3.16 plan, ruling 2).
                column.Item().PageBreak();
                Heading(column, "Spans");
                column.Item().DefaultTextStyle(style => style.Hyphenate(false)).Text(text =>
                {
                    text.Span(Chemistry);
                    text.Span("2").Subscript();
                    text.Span("SO");
                    text.Span("4").Subscript();
                    text.Span(Volume);
                    text.Span("3").Superscript();
                    text.Span(Footnote);
                    text.Span("1").Superscript();
                    text.Span(" ");
                    text.Span(Background).BackgroundColor(Yellow);
                });
                column.Item().DefaultTextStyle(style => style.Hyphenate(false)).Text(text =>
                {
                    text.Span("Underlines:");
                    foreach (var style in Enum.GetValues<TextLineStyle>())
                    {
                        text.Span(" ");
                        text.Span(style.ToString().ToLowerInvariant()).Underline(style, Red);
                    }

                    text.Span(". Strikethroughs:");
                    foreach (var style in Enum.GetValues<TextLineStyle>())
                    {
                        text.Span(" ");
                        text.Span(style.ToString().ToLowerInvariant()).Strikethrough(style, Red);
                    }

                    text.Span(".");
                });
            });
        });
    });

    private static void Heading(ColumnBuilder column, string text) => column.Item().PaddingTop(6).Text(text).FontSize(14).Bold();

    // A specimen's row: its label, the name in bold over the tag, and its paragraph, justified in its language.
    private static void AddSpecimen(ColumnBuilder column, Specimen specimen, Action<TextBuilder> compose) =>
        column.Item().Row(row =>
        {
            row.Spacing(12);
            row.Fixed(84).Text(text =>
            {
                text.Span(specimen.Name).Bold();
                text.Span("\n" + specimen.Tag).FontSize(9);
            });
            row.Fixed(SpecimenWidth).DefaultTextStyle(style => style.Language(specimen.Tag)).Text(text =>
            {
                text.Justify();
                compose(text);
            });
        });

    private sealed record Specimen(string Name, string Tag, string Text, string File, int LeftMin, int RightMin, string[] Splits);
}
