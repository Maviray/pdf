using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Skill;

// The samples of the skill's page on text and fonts, and what the page says about them.
public sealed class TextSamplesTests
{
    private const double Margin = 40;

    [Fact]
    public void EachSpanHasItsStyle()
    {
        var path = SampleDocument.SaveContent(container =>
        {
            // skill begin: spans
            container.DefaultTextStyle(style => style.FontSize(11)).Column(column =>
            {
                column.Item().Text("Terms of delivery").FontSize(16).Bold();
                column.Item().Text(text =>
                {
                    text.Span("Delivery within ");
                    text.Span("14 days").Bold().FontColor(Color.FromHex("#B00020"));
                    text.Span(" of the order");
                    text.Span("1").Superscript();
                    text.Span(".");
                });
            });
            // skill end: spans
        });

        Assert.Equal(["Terms of delivery Delivery within 14 days of the order1."], SampleDocument.Pages(path));
        Assert.Equal(["NotoSans-Bold", "NotoSans-Regular"], Fonts(path));
    }

    [Fact]
    public void ADocumentUsesItsOwnFonts()
    {
        var (regularPath, boldPath) = (TestFonts.DejaVuSansPath("Regular"), TestFonts.DejaVuSansPath("Bold"));

        // skill begin: own-fonts
        var fonts = new FontRegistry()
            .Register("Company Sans", regularPath)
            .Register("Company Sans", boldPath);

        var letter = Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(fonts));
            document.Page(page =>
            {
                page.DefaultTextStyle(style => style.FontFamily("Company Sans"));
                page.Content().Column(column =>
                {
                    column.Item().Text("In the regular face");
                    column.Item().Text("In the bold face").Bold();
                });
            });
        });
        // skill end: own-fonts

        var path = GeneratedFiles.Save(letter.ToBytes());
        Qpdf.Check(path);
        Assert.Equal(["DejaVuSans", "DejaVuSans-Bold"], Fonts(path));
    }

    [Fact]
    public void AnInstalledFamilyIsFoundByItsName()
    {
        var folder = Path.GetDirectoryName(TestFonts.DejaVuSansPath("Regular"))!;

        // skill begin: installed-fonts
        var catalog = FontCatalog.Scan([folder]);
        var fonts = new FontRegistry().RegisterNotoSans();
        var family = fonts.TryRegisterSystemFamily("DejaVu Sans", catalog) ? "DejaVu Sans" : "Noto Sans";
        // skill end: installed-fonts

        var path = SampleDocument.Save(document =>
        {
            document.Settings(settings => settings.Fonts(fonts));
            document.Page(page => page.Content().Text("found").FontFamily(family));
        });
        Assert.Equal(["DejaVuSans"], Fonts(path));
        Assert.False(fonts.TryRegisterSystemFamily("No Such Family", catalog));
    }

    [Fact]
    public void AFallbackHasTheSymbols()
    {
        var symbolFontPath = TestFonts.DejaVuSansPath("Regular");

        // skill begin: fallback
        var fonts = new FontRegistry().RegisterNotoSans().Register("DejaVu Sans", symbolFontPath);

        var receipt = Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(fonts));
            document.Page(page =>
            {
                page.DefaultTextStyle(style => style.FontFamily("Noto Sans", "DejaVu Sans"));
                page.Content().Text("\u2713 delivered, \u2717 not installed");
            });
        });
        // skill end: fallback

        var path = GeneratedFiles.Save(receipt.ToBytes());
        Qpdf.Check(path);
        Assert.Equal(["DejaVuSans", "NotoSans-Regular"], Fonts(path));
        Assert.Equal(["\u2713 delivered, \u2717 not installed"], SampleDocument.Pages(path));
    }

    [Fact]
    public void LinesAreFullAndWordsAreSplit()
    {
        const string text = "Die Donaudampfschifffahrtsgesellschaft hat uns gebeten, die Versicherungsvertragsbedingungen zusammenzufassen.";

        // skill begin: justified-and-hyphenated
        var patterns = new HyphenationRegistry().RegisterDefaultPatterns();

        var letter = Document.Create(document =>
        {
            document.Settings(settings => settings.Hyphenation(patterns));
            document.Metadata(metadata => metadata.Language("de-DE"));
            document.Page(page =>
            {
                page.Size(PageSize.A5);
                page.Margin(40);
                page.Content().Width(180).Text(paragraph =>
                {
                    paragraph.Justify();
                    paragraph.Span(text);
                });
            });
        });
        // skill end: justified-and-hyphenated

        FontRegistry.Default.RegisterNotoSans();
        var path = GeneratedFiles.Save(letter.ToBytes());
        Qpdf.Check(path);
        var lines = Poppler.ExtractRawText(path, 1).Split(['\r', '\n', '\f'], StringSplitOptions.RemoveEmptyEntries);
        Assert.InRange(lines.Count(line => line.EndsWith('\u00AD')), 2, lines.Length - 1);
        Assert.Equal(Margin + 180, Poppler.Words(path, 1).Max(word => word.XMax), 1.0);
    }

    [Fact]
    public void ParagraphsStandApart()
    {
        var path = SampleDocument.SaveContent(container =>
        {
            // skill begin: paragraphs
            container.Text(text =>
            {
                text.ParagraphSpacing(6);
                text.FirstLineIndent(12);
                text.Span("First paragraph.\nSecond paragraph, with ");
                text.Span("a bold end.").Bold();
            });
            // skill end: paragraphs
        });

        var words = Poppler.Words(path, 1);
        var (first, second) = (words.First(word => word.Text == "First"), words.First(word => word.Text == "Second"));
        Assert.Equal(Margin + 12, first.XMin, 1.0);
        Assert.Equal(Margin + 12, second.XMin, 1.0);
        Assert.Equal(6, second.YMin - first.YMax, 1.0);
    }

    [Fact]
    public void ABadgeStandsInTheLine()
    {
        var path = SampleDocument.SaveContent(container =>
        {
            // skill begin: inline
            container.Text(text =>
            {
                text.Span("Status: ");
                text.Inline(InlineAlignment.Middle).Background(Color.FromHex("#2E7D32")).PaddingHorizontal(4)
                    .Text("PAID").FontColor(Color.White);
                text.Span(" on 24 November 2026");
            });
            // skill end: inline
        });

        var words = Poppler.Words(path, 1);
        Assert.Equal(["Status:", "PAID", "on", "24", "November", "2026"], words.Select(word => word.Text));
        Assert.InRange(words[1].XMin - words[0].XMax, 4, 8);
    }

    // The names of the embedded fonts, without their subsets' tags.
    private static IEnumerable<string> Fonts(string path) =>
        Poppler.ListFonts(path).Select(font => font.Name.Split('+')[^1]).Order(StringComparer.Ordinal);
}
