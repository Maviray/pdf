using Maviray.Pdf.Tests.Text.Hyphenation;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Hyphenation in documents (spec HY-01, RG-01), read back through poppler, in Noto Sans at 30 pt on pages 260 pt wide
// inside their margins, with the test patterns registered as en. "hyphenation hy" and its hyphen are 229.7 pt and
// "hyphenation hyphen" 292.5, so the first line ends at hy-. The hyphen copies out as U+00AD (T-07).
public sealed class HyphenationDocumentTests
{
    private const string Words = "hyphenation hyphenation hyphenation";
    private const string FirstLine = "hyphenation hy\u00AD";

    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();
    private static readonly HyphenationRegistry English = new HyphenationRegistry().Register(TestHyphenationPatterns.English);

    // PDFium reads the hyphen, U+00AD at a line's end, as its soft-hyphen marker U+FFFE, joining the lines, and Chrome's
    // viewer leaves the marker out when it copies, so the copy holds each word whole.
    [Fact]
    public void TheMetadataLanguageHyphenates()
    {
        var path = Save(Sample("en", English, text => text.Span(Words)));
        var lines = Lines(path);

        Assert.Equal(FirstLine, lines[0]);
        Assert.Equal(Words, Joined(lines));
        var copied = Pdfium.Text(path, 1).Replace("\uFFFE", string.Empty, StringComparison.Ordinal);
        Assert.Equal(Words, string.Join(' ', copied.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));
    }

    [Fact]
    public void ASpanLanguageOverridesTheDocuments()
    {
        var english = Lines(Save(Sample("de", English, text => text.Span(Words).Language("en")), "english"));
        var german = Lines(Save(Sample("en", English, text => text.Span(Words).Language("de")), "german"));

        Assert.Equal(FirstLine, english[0]);
        Assert.DoesNotContain(german, line => line.EndsWith('\u00AD'));
    }

    [Fact]
    public void HyphenateFalseKeepsAStylesWordsWhole()
    {
        var lines = Lines(Save(Sample("en", English, text => text.Span(Words).Hyphenate(false))));

        Assert.DoesNotContain(lines, line => line.EndsWith('\u00AD'));
        Assert.Equal(["hyphenation", "hyphenation", "hyphenation"], lines);
    }

    // On pages with room for one line, the first page ends at hy-, and the next starts with the rest of the word
    // (Review Focus 1).
    [Fact]
    public void AHyphenatedLineEndsAPage()
    {
        var path = Save(Sample("en", English, text => text.Span(Words), height: 100));

        var pages = Poppler.ExtractText(path).Split('\f');
        Assert.Equal(FirstLine, pages[0].Trim('\r', '\n', ' '));
        Assert.StartsWith("phenation", pages[1].Trim('\r', '\n', ' '), StringComparison.Ordinal);
    }

    // A contents title wraps as its heading does (plan ruling 9). On pages 360 pt wide inside their margins, the title has
    // 360 less the number and four 15 pt pitches, about 283 pt: "hyphenation hy" and its hyphen fit, and "hyphenation
    // hyphenation" doesn't.
    [Fact]
    public void AContentsTitleHyphenatesAsItsHeadingDoes()
    {
        var path = GeneratedFiles.Save(Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Hyphenation(English).Deterministic());
            document.Metadata(metadata => metadata.Language("en"));
            document.Page(page =>
            {
                page.Size(400, 400).Margin(20);
                page.DefaultTextStyle(style => style.FontSize(30));
                page.Content().Column(column =>
                {
                    column.Item().TableOfContents();
                    column.Item().PageBreak();
                    column.Item().Heading(Words, 1).Text(Words);
                });
            });
        }).ToBytes());

        var pages = Poppler.ExtractText(path, physicalLayout: true).Split('\f');
        Assert.Contains(PageLines(pages[0]), line => line.EndsWith('\u00AD'));
        Assert.Contains(PageLines(pages[1]), line => line.EndsWith('\u00AD'));
    }

    // The patterns package's German file in a document (HY-03): each line that ends in the hyphen ends at one of the
    // word's points, Zah-lungs-be-din-gun-gen, and the copy holds each word whole. At 20 pt the word fits a line whole,
    // so every split is the ordinary kind, of a word at the line's end that doesn't fit.
    [Fact]
    public void ThePackagesGermanPatternsHyphenateADocument()
    {
        const string german = "Zahlungsbedingungen Zahlungsbedingungen Zahlungsbedingungen Zahlungsbedingungen Zahlungsbedingungen";
        var path = Save(Sample("de-DE", new HyphenationRegistry().RegisterDefaultPatterns(), text => text.Span(german).FontSize(20)));
        var lines = Lines(path);

        var hyphenated = lines.Where(line => line.EndsWith('\u00AD')).ToList();
        Assert.NotEmpty(hyphenated);
        Assert.All(hyphenated, line => Assert.Contains(
            line.TrimEnd('\u00AD').Split(' ')[^1],
            new[] { "Zah", "Zahlungs", "Zahlungsbe", "Zahlungsbedin", "Zahlungsbedingun" }));
        Assert.Equal(german, Joined(lines));
        var copied = Pdfium.Text(path, 1).Replace("\uFFFE", string.Empty, StringComparison.Ordinal);
        Assert.Equal(german, string.Join(' ', copied.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));
    }

    // A document in de with only English patterns hyphenates nothing, and is the one it is with none (RG-01).
    [Fact]
    public void NoMatchingPatternsWriteTheSameBytes() =>
        Assert.Equal(
            Sample("de", new HyphenationRegistry(), text => text.Span(Words)).ToBytes(),
            Sample("de", English, text => text.Span(Words)).ToBytes());

    private static Document Sample(string language, HyphenationRegistry registry, Action<TextBuilder> compose, double height = 300) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Hyphenation(registry).Deterministic());
        document.Metadata(metadata => metadata.Language(language));
        document.Page(page =>
        {
            page.Size(300, height).Margin(20);
            page.DefaultTextStyle(style => style.FontSize(30));
            page.Content().Text(compose);
        });
    });

    private static string Save(Document document, string suffix = "", [System.Runtime.CompilerServices.CallerMemberName] string name = "") =>
        GeneratedFiles.Save(document.ToBytes(), name: name + suffix);

    // pdftotext's lines in physical layout, which keeps a line that ends in a hyphen apart from the next, without the
    // indent, spaces and carriage returns around them, and none empty.
    private static List<string> Lines(string path) =>
        [.. Poppler.ExtractText(path, physicalLayout: true).Split('\n', '\f').Select(line => line.Trim(' ', '\r')).Where(line => line.Length > 0)];

    // One page's lines, as Lines gives them.
    private static List<string> PageLines(string page) =>
        [.. page.Split('\n').Select(line => line.Trim(' ', '\r')).Where(line => line.Length > 0)];

    // The lines joined, a line that ends in the hyphen joined to the next without it.
    private static string Joined(List<string> lines) => string.Join(' ', lines).Replace("\u00AD ", string.Empty, StringComparison.Ordinal);
}
