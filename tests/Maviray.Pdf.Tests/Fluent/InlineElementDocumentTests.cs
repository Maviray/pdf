using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Elements set in a text's lines, in documents (spec IE-01; P3.15 plan, rulings 1 to 7), in Noto Sans at 12 pt on pages of
// 300 by 400 pt with margins of 20, written uncompressed so their content can be read from the bytes. Each run of text has
// its own text matrix, which gives its left edge and its baseline, and the image's cm gives its box. rgb.jpg is 48 by 32,
// so it is stretched to 12 by 12.
public sealed class InlineElementDocumentTests
{
    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    private static readonly byte[] Rgb = TestImages.Bytes("rgb.jpg");

    private static readonly Regex Run = new(@"BT\n(?:/\S+ \S+ Tf\n)?1 0 0 1 (\S+) (\S+) Tm\n", RegexOptions.CultureInvariant);

    private static readonly Regex Picture = new(@"(\S+) 0 0 (\S+) (\S+) (\S+) cm\n/Im\d+ Do\n", RegexOptions.CultureInvariant);

    private static readonly string Replacement = ((char)0xFFFC).ToString();

    [Fact]
    public void ABaselineImageStandsOnTheBaseline()
    {
        var content = Content(Save(Sample(text =>
        {
            text.Span("ab");
            text.Inline().Width(12).Height(12).Image(Rgb, ImageFit.Stretch);
            text.Span("cd");
        })));

        var runs = Runs(content);
        var image = Image(content);
        Assert.Equal(2, runs.Count);
        Assert.Equal(runs[0].Y, runs[1].Y, 0.001);
        Assert.Equal(12, image.Width, 0.001);
        Assert.Equal(12, image.Height, 0.001);
        Assert.Equal(runs[0].Y, image.Y, 0.001);
        Assert.Equal(image.X + image.Width, runs[1].X, 0.001);
    }

    // Noto Sans' x-height is 536 units of 1,000, 6.432 pt at 12 pt, so the image's centre is 3.216 pt above the baseline.
    [Fact]
    public void AMiddleImageIsCentredOnHalfTheXHeight()
    {
        var content = Content(Save(Sample(text =>
        {
            text.Span("ab");
            text.Inline(InlineAlignment.Middle).Width(12).Height(12).Image(Rgb, ImageFit.Stretch);
            text.Span("cd");
        })));

        var runs = Runs(content);
        var image = Image(content);
        Assert.Equal(2, runs.Count);
        Assert.Equal(runs[0].Y + 3.216, image.Y + (image.Height / 2), 0.001);
        Assert.Equal(image.X + image.Width, runs[1].X, 0.001);
    }

    // The element's character, U+FFFC, is never drawn, so nothing copies out for the image.
    [Fact]
    public void NothingCopiesOutForAnElement()
    {
        var path = Save(Sample(text =>
        {
            text.Span("Price ");
            text.Inline().Width(12).Height(12).Image(Rgb, ImageFit.Stretch);
            text.Span(" each");
        }));

        foreach (var copied in new[] { Poppler.ExtractText(path), Pdfium.Text(path, 1) })
        {
            Assert.DoesNotContain(Replacement, copied, StringComparison.Ordinal);
            Assert.Equal("Price each", Collapse(copied));
        }
    }

    // The inline text is drawn between the runs before and after it, so both read it in its place, in each alignment:
    // a Baseline note's baseline is 4.5 pt above the line's (the final review, Important 1).
    [Theory]
    [InlineData(InlineAlignment.Baseline)]
    [InlineData(InlineAlignment.Middle)]
    [InlineData(InlineAlignment.Top)]
    public void TextInAnElementCopiesOutAsItsOwn(InlineAlignment alignment)
    {
        var path = Save(
            Sample(text =>
            {
                text.Span("see ");
                text.Inline(alignment).Border(1, Color.Black).Text("note");
                text.Span(" here");
            }),
            $"{nameof(TextInAnElementCopiesOutAsItsOwn)}-{alignment}");

        foreach (var copied in new[] { Poppler.ExtractText(path), Pdfium.Text(path, 1) })
        {
            Assert.Equal("see note here", Collapse(copied));
        }
    }

    // A note in a wrapped text's second line copies out in its place there.
    [Fact]
    public void TextInAnElementCopiesOutInItsLine()
    {
        const string Before = "The first line is long enough to wrap, and then the second line holds a";
        const string After = "in its middle, and the text goes on to its end.";
        var path = Save(Sample(text =>
        {
            text.Span(Before + " ");
            text.Inline().Border(1, Color.Black).Text("note");
            text.Span(" " + After);
        }));

        foreach (var copied in new[] { Poppler.ExtractText(path), Pdfium.Text(path, 1) })
        {
            Assert.Equal($"{Before} note {After}", Collapse(copied));
        }
    }

    private static List<(double X, double Y)> Runs(string content) =>
        Run.Matches(content).Select(match => (X: Number(match.Groups[1].Value), Y: Number(match.Groups[2].Value))).ToList();

    private static (double X, double Y, double Width, double Height) Image(string content)
    {
        var match = Assert.Single(Picture.Matches(content));
        return (Number(match.Groups[3].Value), Number(match.Groups[4].Value), Number(match.Groups[1].Value), Number(match.Groups[2].Value));
    }

    private static string Collapse(string copied) => Regex.Replace(copied, @"\s+", " ").Trim();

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
