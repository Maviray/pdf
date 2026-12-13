using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Paragraph spacing, first-line indents and line limits in documents (spec PA-01, PA-02; P3.14 plan, rulings 2 to 5), in
// Noto Sans at 12 pt on pages of 300 by 400 pt with margins of 20, written uncompressed so their content can be read from
// the bytes. Each line is one run, so its text matrix gives its left edge and its baseline.
public sealed class ParagraphFeaturesDocumentTests
{
    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    private static readonly Regex Run = new(@"BT\n(?:/\S+ \S+ Tf\n)?1 0 0 1 (\S+) (\S+) Tm\n", RegexOptions.CultureInvariant);

    private static readonly string[] Sentences =
    [
        "Alpha bravo charlie delta echo foxtrot golf hotel india juliett kilo.",
        "Lima mike november oscar papa quebec romeo sierra tango uniform.",
        "Victor whiskey xray yankee zulu alpha bravo charlie delta echo.",
        "Zeppelin quartz marmalade.",
    ];

    // Each paragraph's first line starts 12 pt in, at x 32, and the others at the margin; a paragraph's first baseline
    // is 6 pt further from the line above than a wrapped line's is.
    [Fact]
    public void IndentAndSpacingSitWhereTheyAreSet()
    {
        var content = Content(Save(Sample(text => text.FirstLineIndent(12).ParagraphSpacing(6).Span(string.Join("\n", Sentences[..3])))));

        var lines = Run.Matches(content).Select(match => (X: Number(match.Groups[1].Value), Y: Number(match.Groups[2].Value))).ToList();
        var firsts = Enumerable.Range(0, lines.Count).Where(i => Math.Abs(lines[i].X - 32) < 0.001).ToList();
        Assert.Equal(3, firsts.Count);
        Assert.Equal(0, firsts[0]);
        Assert.True(lines.Count >= 6, $"{lines.Count} lines");
        Assert.All(Enumerable.Range(0, lines.Count).Except(firsts), i => Assert.Equal(20, lines[i].X, 0.001));
        var gap = lines[0].Y - lines[1].Y;
        for (var i = 1; i < lines.Count; i++)
        {
            Assert.Equal(firsts.Contains(i) ? gap + 6 : gap, lines[i - 1].Y - lines[i].Y, 0.001);
        }
    }

    // pdftotext and PDFium both copy U+2026 out as itself.
    [Fact]
    public void ACutTextEndsInAnEllipsisAndCopiesOut()
    {
        var path = Save(Sample(text => text.MaxLines(2).Span(string.Join(" ", Sentences))));

        foreach (var copied in new[] { Poppler.ExtractText(path), Pdfium.Text(path, 1) })
        {
            var lines = copied.Split(['\r', '\n', '\f'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            Assert.Equal(2, lines.Length);
            Assert.EndsWith("\u2026", lines[1], StringComparison.Ordinal);
            Assert.DoesNotContain("Zeppelin", copied, StringComparison.Ordinal);
        }
    }

    private static Document Sample(Action<TextBuilder> compose) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Deterministic().Compression(CompressionLevel.NoCompression));
        document.Page(page =>
        {
            page.Size(300, 400).Margin(20);
            page.DefaultTextStyle(style => style.FontSize(12));
            page.Content().Text(compose);
        });
    });

    private static string Save(Document document, [System.Runtime.CompilerServices.CallerMemberName] string name = "") =>
        GeneratedFiles.Save(document.ToBytes(), name: name);

    private static string Content(string path) => Encoding.Latin1.GetString(File.ReadAllBytes(path));

    private static double Number(string text) => double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
}
