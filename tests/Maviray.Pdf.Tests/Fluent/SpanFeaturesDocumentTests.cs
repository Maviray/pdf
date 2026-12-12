using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Superscripts, subscripts, line styles and backgrounds in documents (spec SP-01 to SP-03; P3.13 plan, rulings 1 to 9),
// in Noto Sans at 12 pt, written uncompressed so their content can be read from the bytes. Noto Sans sets a script at
// 600 of its 1,000 units, so at 7.2 pt, raises a superscript 350 units, 4.2 pt, and lowers a subscript 75, 0.9 pt.
public sealed class SpanFeaturesDocumentTests
{
    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    private static readonly Regex Run = new(@"/\S+ (\S+) Tf\n1 0 0 1 \S+ (\S+) Tm\n", RegexOptions.CultureInvariant);

    [Fact]
    public void RaisedAndLoweredTextSitsByTheFontsValues()
    {
        var content = Content(Save(Sample(text =>
        {
            text.Span("x");
            text.Span("2").Superscript();
            text.Span(" H");
            text.Span("2").Subscript();
            text.Span("O");
        })));

        var runs = Run.Matches(content).Select(match => (Size: Number(match.Groups[1].Value), Y: Number(match.Groups[2].Value))).ToList();
        Assert.Equal([12, 7.2, 12, 7.2, 12], runs.Select(run => run.Size));
        Assert.Equal(4.2, runs[1].Y - runs[0].Y, 0.001);
        Assert.Equal(-0.9, runs[3].Y - runs[2].Y, 0.001);
    }

    // pdftotext keeps each word whole; PDFium starts a new line at a raised character that doesn't overlap the letter
    // before it, so its text is checked with its line breaks removed (ruling 9).
    [Fact]
    public void RaisedAndLoweredTextCopiesOut()
    {
        var path = Save(Sample(text =>
        {
            text.Span("x");
            text.Span("2").Superscript();
            text.Span(" and H");
            text.Span("2").Subscript();
            text.Span("O");
        }));

        var poppler = Poppler.ExtractText(path);
        var pdfium = Pdfium.Text(path, 1).Replace("\r", string.Empty, StringComparison.Ordinal).Replace("\n", string.Empty, StringComparison.Ordinal);
        Assert.Contains("x2", poppler, StringComparison.Ordinal);
        Assert.Contains("H2O", poppler, StringComparison.Ordinal);
        Assert.Contains("x2", pdfium, StringComparison.Ordinal);
        Assert.Contains("H2O", pdfium, StringComparison.Ordinal);
    }

    // A background over a line break, then each line style as an underline and as a strikethrough, in a colour of its
    // own. Both lines' backgrounds, in yellow, are filled before the page's first text, so the second line's covers
    // nothing of the first's (the final review).
    [Fact]
    public void EveryStyleAndABackgroundDraw()
    {
        var red = Color.FromHex("#C00000");
        var path = Save(Sample(text =>
        {
            text.Span("Ein hinterlegter Satz, der lang genug ist, um auf die zweite Zeile umzubrechen.").BackgroundColor(Color.FromHex("#FFFF00"));
            foreach (var style in Enum.GetValues<TextLineStyle>())
            {
                text.Span($" {style}").Underline(style, red);
                text.Span($" {style}").Strikethrough(style, red);
            }
        }));

        Qpdf.Check(path);
        Poppler.Render(path);
        var content = Content(path);
        Assert.True(Regex.Count(content, @"\] 0 d\n") >= 4, "No dash pattern for the dotted and dashed lines.");
        Assert.Contains("W n\n", content, StringComparison.Ordinal);
        Assert.Contains(" c\n", content, StringComparison.Ordinal);
        var fill = content.IndexOf("1 1 0 rg\n", StringComparison.Ordinal);
        Assert.True(fill >= 0 && fill < content.IndexOf("BT\n", StringComparison.Ordinal), "The background isn't filled before the first text.");
        Assert.Matches(new Regex(@"^1 1 0 rg\n\S+ \S+ \S+ \S+ re\nf\n\S+ \S+ \S+ \S+ re\nf\n"), content[fill..]);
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
