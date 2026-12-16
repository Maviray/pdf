using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// The page layers in documents (PG-01, NA-01): under and over each page, across the margins, on every page, and with
// page conditions, page numbers and links as in a header. The content runs over three A4 pages with margins of 50.
public sealed class PageLayersDocumentTests
{
    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    [Fact]
    public void TheBackgroundIsDrawnFirstAndTheForegroundLast()
    {
        var path = GeneratedFiles.Save(Sample(page =>
        {
            page.Header().Text("Kopf");
            page.Footer().Text("Fuss");
            page.Background().Text("Hinten");
            page.Foreground().Text("Vorne");
        }).ToBytes());

        var text = Poppler.ExtractRawText(path, 1);

        var positions = new[] { "Hinten", "Kopf", "Inhalt 1", "Fuss", "Vorne" }.Select(word => text.IndexOf(word, StringComparison.Ordinal)).ToList();
        Assert.DoesNotContain(-1, positions);
        Assert.Equal(positions.Order(), positions);
    }

    [Fact]
    public void TheLayersReachIntoTheMargins()
    {
        var path = GeneratedFiles.Save(Sample(page => page.Background().AlignBottom().AlignRight().Text("Ecke")).ToBytes());

        var word = Poppler.Words(path, 1).Single(word => word.Text == "Ecke");

        Assert.InRange(word.XMax, 545, 595.3);
        Assert.InRange(word.YMax, 792, 841.9);
    }

    [Fact]
    public void ALayerShowsOnEveryPage()
    {
        var path = GeneratedFiles.Save(Sample(page => page.Foreground().Text("KOPIE")).ToBytes());

        var pages = Poppler.ExtractText(path).Split('\f')[..3];

        Assert.All(pages, page => Assert.Contains("KOPIE", page, StringComparison.Ordinal));
    }

    [Fact]
    public void ALayerItemPicksItsPagesWithShowWhen()
    {
        var path = GeneratedFiles.Save(Sample(page => page.Foreground().ShowWhen(info => info.IsLast).Text("Ende")).ToBytes());

        var pages = Poppler.ExtractText(path).Split('\f')[..3];

        Assert.Equal([false, false, true], pages.Select(page => page.Contains("Ende", StringComparison.Ordinal)));
    }

    [Fact]
    public void APageNumberInALayerCountsThePages()
    {
        var path = GeneratedFiles.Save(Sample(page => page.Foreground().Text(text =>
        {
            text.Span("Seite ");
            text.PageNumber();
            text.Span(" von ");
            text.PageCount();
        })).ToBytes());

        var pages = Poppler.ExtractText(path).Split('\f')[..3];

        Assert.All(pages.Select((page, i) => (page, i)), pair => Assert.Contains($"Seite {pair.i + 1} von 3", pair.page, StringComparison.Ordinal));
    }

    [Fact]
    public void ALinkInALayerIsOnEveryPage()
    {
        var path = GeneratedFiles.Save(Sample(page => page.Foreground().Hyperlink("https://example.com/").Text("Web")).ToBytes());

        var file = Encoding.Latin1.GetString(File.ReadAllBytes(path));

        Assert.Equal(3, Regex.Count(file, "/Subtype /Link"));
    }

    [Fact]
    public void ASecondBackgroundLayerThrows()
    {
        var page = new PageBuilder();
        page.Background(Color.FromHex("#FFFFFF"));
        _ = page.Background();

        var error = Assert.Throws<InvalidOperationException>(() => page.Background());

        Assert.Equal("The page set's background layer was already asked for: each slot takes one call.", error.Message);
    }

    [Fact]
    public void ASecondForegroundLayerThrows()
    {
        var page = new PageBuilder();
        _ = page.Foreground();

        var error = Assert.Throws<InvalidOperationException>(() => page.Foreground());

        Assert.Equal("The page set's foreground layer was already asked for: each slot takes one call.", error.Message);
    }

    private static Document Sample(Action<PageBuilder> layers) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Deterministic().Compression(CompressionLevel.NoCompression));
        document.Page(page =>
        {
            page.Size(PageSize.A4);
            page.Margin(50);
            page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10));
            layers(page);
            page.Content().Column(column =>
            {
                for (var n = 1; n <= 3; n++)
                {
                    if (n > 1)
                    {
                        column.Item().PageBreak();
                    }

                    column.Item().Text($"Inhalt {n}");
                }
            });
        });
    });
}
