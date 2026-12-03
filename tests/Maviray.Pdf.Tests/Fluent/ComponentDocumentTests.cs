using System.Globalization;
using Maviray.Pdf.Drawing;
using Maviray.Pdf.Fluent.Nodes;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Components in documents (spec CO-02, CO-03): a static one writes what its content would, and a page component is
// composed for every page it stands on, with what the page knows once it has settled (CO-04).
public sealed class ComponentDocumentTests
{
    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    [Fact]
    public void AStaticComponentWritesWhatItsContentWould()
    {
        var withComponent = Sample(content: content => content.Column(column =>
        {
            column.Item().Component(new Address());
            column.Item().Component(new Address());
        })).ToBytes();
        var inline = Sample(content: content => content.Column(column =>
        {
            column.Item().Column(address => Address.Lines(address));
            column.Item().Column(address => Address.Lines(address));
        })).ToBytes();

        Assert.Equal(inline, withComponent);
    }

    [Fact]
    public void AFooterPageComponentIsComposedForEveryPage()
    {
        var path = GeneratedFiles.Save(Sample(page => page.Footer().Component(new PageState()), ThreePages).ToBytes());

        var pages = Poppler.ExtractText(path).Split('\f');

        Assert.Contains("Seite 1/3 erste letzte:nein", pages[0], StringComparison.Ordinal);
        Assert.Contains("Seite 2/3 weitere letzte:nein", pages[1], StringComparison.Ordinal);
        Assert.Contains("Seite 3/3 weitere letzte:ja", pages[2], StringComparison.Ordinal);
    }

    [Fact]
    public void AHeaderPageComponentIsComposedForEveryPage()
    {
        var path = GeneratedFiles.Save(Sample(page => page.Header().Component(new PageState()), ThreePages).ToBytes());

        var pages = Poppler.ExtractText(path).Split('\f');

        Assert.Contains("Seite 1/3 erste letzte:nein", pages[0], StringComparison.Ordinal);
        Assert.Contains("Seite 2/3 weitere letzte:nein", pages[1], StringComparison.Ordinal);
        Assert.Contains("Seite 3/3 weitere letzte:ja", pages[2], StringComparison.Ordinal);
    }

    [Fact]
    public void OneInATableHeaderRowShowsEachPagesNumber()
    {
        var path = GeneratedFiles.Save(Sample(content: content => content.Table(table =>
        {
            table.Columns(columns => columns.Flex());
            table.Header(header => header.Cell().Component(new Numbered("Kopf")));
            for (var row = 1; row <= 150; row++)
            {
                table.Cell().Text($"Zeile {row}");
            }
        })).ToBytes());

        var pages = Poppler.ExtractText(path).Split('\f');

        Assert.Equal("3", Poppler.Info(path)["Pages"]);
        for (var n = 1; n <= 3; n++)
        {
            Assert.Contains($"Kopf {n}", pages[n - 1], StringComparison.Ordinal);
            Assert.Single(Enumerable.Range(1, 3), other => pages[n - 1].Contains($"Kopf {other}", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void OneInTheContentThatDoesntFitMovesToTheNextPageWhole()
    {
        var path = GeneratedFiles.Save(Sample(content: content => content.Column(column =>
        {
            column.Item().Height(700).Text("Füller");
            column.Item().Component(new ThreeLines());
        })).ToBytes());

        var pages = Poppler.ExtractText(path).Split('\f');

        Assert.DoesNotContain("Zeile", pages[0], StringComparison.Ordinal);
        Assert.Contains("Zeile 1 auf Seite 2", pages[1], StringComparison.Ordinal);
        Assert.Contains("Zeile 3 auf Seite 2", pages[1], StringComparison.Ordinal);
    }

    [Fact]
    public void OneInATableFooterRowShowsEachPagesNumber()
    {
        var path = GeneratedFiles.Save(Sample(content: content => content.Table(table =>
        {
            table.Columns(columns => columns.Flex());
            for (var row = 1; row <= 150; row++)
            {
                table.Cell().Text($"Zeile {row}");
            }

            table.Footer(footer => footer.Cell().Component(new Numbered("Fuß")));
        })).ToBytes());

        var pages = Poppler.ExtractText(path).Split('\f');

        Assert.Equal("3", Poppler.Info(path)["Pages"]);
        for (var n = 1; n <= 3; n++)
        {
            Assert.Contains($"Fuß {n}", pages[n - 1], StringComparison.Ordinal);
            Assert.Single(Enumerable.Range(1, 3), other => pages[n - 1].Contains($"Fuß {other}", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void ItTakesTheTextStyleWhereItStands()
    {
        var path = GeneratedFiles.Save(Sample(content: content => content.DefaultTextStyle(style => style.FontSize(14)).Column(column =>
        {
            column.Item().Text("Vergleich");
            column.Item().Component(new ThreeLines());
        })).ToBytes());

        var words = Poppler.Words(path, 1);
        var (inline, composed) = (words.Single(word => word.Text == "Vergleich"), words.First(word => word.Text == "Zeile"));

        Assert.Equal(inline.YMax - inline.YMin, composed.YMax - composed.YMin, 3);
        Assert.True(inline.YMax - inline.YMin > 18, "The text isn't 14 pt.");
    }

    [Fact]
    public void AnExceptionFromComposePropagatesAndNothingIsWritten()
    {
        using var output = new MemoryStream();

        var error = Assert.Throws<InvalidOperationException>(() => Sample(page => page.Footer().Component(new Failing()), ThreePages).Save(output));

        Assert.Equal("Komponente", error.Message);
        Assert.Equal(0, output.Length);
    }

    [Fact]
    public void ACmykJpegItComposesUnderPdfAIsRefusedBeforeAnythingIsWritten()
    {
        using var output = new MemoryStream();
        var document = Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Deterministic().Conformance(PdfConformance.PdfA2b));
            document.Page(page =>
            {
                page.Size(PageSize.A4);
                page.DefaultTextStyle(style => style.FontFamily("Noto Sans"));
                page.Content().Component(new CmykImage());
            });
        });

        var error = Assert.Throws<InvalidOperationException>(() => document.Save(output));

        Assert.Contains("CMYK JPEG", error.Message, StringComparison.Ordinal);
        Assert.Equal(0, output.Length);
    }

    [Fact]
    public async Task TwoSavesOnTwoThreadsGiveTheSameBytes()
    {
        var document = Sample(page => page.Footer().Component(new PageState()), ThreePages);

        var saves = await Task.WhenAll(Task.Run(document.ToBytes), Task.Run(document.ToBytes));

        Assert.Equal(saves[0], saves[1]);
    }

    // An image a page component places on every page, in every pass, is held once for the PDF/A check (NFR-05; P2.15
    // review).
    [Fact]
    public void AnImageAPageComponentPlacesOnEveryPageIsHeldOnce()
    {
        var images = new PlacedImages();
        var page = new PageBuilder();
        page.Size(PageSize.A4);
        page.DefaultTextStyle(style => style.FontFamily("Noto Sans"));
        page.Header().Component(new Logo());
        ThreePages(page.Content());

        var set = page.Build(Fonts, images);
        _ = LayoutEngine.Generate([set], NullCanvas.Instance);

        Assert.Single(images.Images);
    }

    [Fact]
    public void NullComponentsThrow()
    {
        Assert.Throws<ArgumentNullException>(() => Sample(content: content => content.Component((IComponent)null!)).ToBytes());
        Assert.Throws<ArgumentNullException>(() => Sample(content: content => content.Component((IPageComponent)null!)).ToBytes());
    }

    private static void ThreePages(IContainer content) => content.Column(column =>
    {
        column.Item().Text("Eins");
        column.Item().PageBreak();
        column.Item().Text("Zwei");
        column.Item().PageBreak();
        column.Item().Text("Drei");
    });

    private static Document Sample(Action<PageBuilder>? slots = null, Action<IContainer>? content = null) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Deterministic());
        document.Page(page =>
        {
            page.Size(PageSize.A4);
            page.Margin(20, Unit.Millimetre);
            page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10));
            slots?.Invoke(page);
            content?.Invoke(page.Content());
        });
    });

    private sealed class Address : IComponent
    {
        public static void Lines(ColumnBuilder column)
        {
            column.Item().Text("Maviray GmbH").Bold();
            column.Item().Text("Hohenzollernring 72");
            column.Item().Text("50672 Köln");
        }

        public void Compose(IContainer container) => container.Column(Lines);
    }

    private sealed class PageState : IPageComponent
    {
        public void Compose(IContainer container, PageInfo page) => container.Text(string.Create(
            CultureInfo.InvariantCulture,
            $"Seite {page.Number}/{page.Count} {(page.IsFirst ? "erste" : "weitere")} letzte:{(page.IsLast ? "ja" : "nein")}"));
    }

    private sealed class ThreeLines : IPageComponent
    {
        public void Compose(IContainer container, PageInfo page) => container.Column(column =>
        {
            for (var line = 1; line <= 3; line++)
            {
                column.Item().Text(string.Create(CultureInfo.InvariantCulture, $"Zeile {line} auf Seite {page.Number}"));
            }
        });
    }

    private sealed class Numbered(string word) : IPageComponent
    {
        public void Compose(IContainer container, PageInfo page) =>
            container.Text(string.Create(CultureInfo.InvariantCulture, $"{word} {page.Number}"));
    }

    private sealed class Failing : IPageComponent
    {
        public void Compose(IContainer container, PageInfo page) => throw new InvalidOperationException("Komponente");
    }

    private sealed class Logo : IPageComponent
    {
        public void Compose(IContainer container, PageInfo page) => container.Width(48).Image(TestImages.Bytes("rgb.jpg"));
    }

    private sealed class CmykImage : IPageComponent
    {
        public void Compose(IContainer container, PageInfo page) => container.Width(48).Image(TestImages.Bytes("cmyk-adobe.jpg"));
    }
}
