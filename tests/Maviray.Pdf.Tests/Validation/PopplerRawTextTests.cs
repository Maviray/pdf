using Maviray.Pdf.Tests.Text.Hyphenation;

namespace Maviray.Pdf.Tests.Validation;

// pdftotext's raw mode (P3.16 plan, ruling 4) keeps a line's hyphen, where its default mode joins the line to the next and
// drops the hyphen, so its first line holds all three words. The document is
// HyphenationDocumentTests.TheMetadataLanguageHyphenates's: the test patterns as en, in Noto Sans at 30 pt, on a page
// 260 pt wide inside its margins, so the first line ends at hy and U+00AD.
public sealed class PopplerRawTextTests
{
    private const string Words = "hyphenation hyphenation hyphenation";

    [Fact]
    public void TheRawModeKeepsTheLinesHyphen()
    {
        var path = GeneratedFiles.Save(Document.Create(document =>
        {
            document.Settings(settings => settings
                .Fonts(new FontRegistry().RegisterNotoSans())
                .Hyphenation(new HyphenationRegistry().Register(TestHyphenationPatterns.English))
                .Deterministic());
            document.Metadata(metadata => metadata.Language("en"));
            document.Page(page =>
            {
                page.Size(300, 300).Margin(20);
                page.DefaultTextStyle(style => style.FontSize(30));
                page.Content().Text(text => text.Span(Words));
            });
        }).ToBytes());

        Assert.Equal("hyphenation hy" + (char)0x00AD, FirstLine(Poppler.ExtractRawText(path, 1)));
        Assert.Equal(Words, FirstLine(Poppler.ExtractText(path)));
    }

    private static string FirstLine(string text) => text.Split('\n')[0].TrimEnd('\r');
}
