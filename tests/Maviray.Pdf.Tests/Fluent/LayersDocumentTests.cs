using System.Globalization;
using Maviray.Pdf.Fluent.Nodes;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Elements;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Tests.Validation;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Fluent;

// Layers in documents (spec CO-07): a watermark, a page component, a tally and a condition in a layer over three pages of
// text, each repeating on every page, and the checks at the call.
public sealed class LayersDocumentTests
{
    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();
    private static readonly RgbColor Red = new(1, 0, 0);
    private static readonly RgbColor Green = new(0, 1, 0);
    private static readonly RgbColor Grey = new(0.5, 0.5, 0.5);
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly Size Space = new(495, 742);

    [Fact]
    public void AWatermarkStandsAtTheSamePlaceOnEveryPage()
    {
        var path = GeneratedFiles.Save(Sample(layers => layers.Layer().AlignCenter().AlignMiddle().Text("KOPIE").FontSize(60)).ToBytes());

        Assert.Equal("3", Poppler.Info(path)["Pages"]);
        var marks = Enumerable.Range(1, 3).Select(page => Assert.Single(Poppler.Words(path, page), word => word.Text == "KOPIE")).ToList();
        Assert.All(marks, mark => Assert.Equal(marks[0], mark));
    }

    [Fact]
    public void APageComponentInALayerWritesEachPage()
    {
        var path = GeneratedFiles.Save(Sample(layers => layers.Layer().AlignBottom().AlignRight().Component(new Numbered())).ToBytes());

        var pages = Poppler.ExtractText(path).Split('\f')[..3];

        Assert.Equal([true, true, true], pages.Select((page, i) => page.Contains($"Seite {i + 1}", StringComparison.Ordinal)));
    }

    [Fact]
    public void ATallyInALayerAddsOnEveryPage()
    {
        var path = GeneratedFiles.Save(Sample(
            layers => layers.Layer().AlignRight().Tally("n", 1m).Text("Stempel"),
            page => page.Footer().Component(new Printed("n"))).ToBytes());

        var pages = Poppler.ExtractText(path).Split('\f')[..3];

        Assert.All(pages, page => Assert.Contains("n=1", page, StringComparison.Ordinal));
    }

    [Fact]
    public void AConditionInALayerShowsOnTheChosenPagesOnly()
    {
        var path = GeneratedFiles.Save(Sample(layers => layers.Layer().AlignRight().ShowWhen(page => !page.IsFirst).Text("Fortsetzung")).ToBytes());

        var pages = Poppler.ExtractText(path).Split('\f')[..3];

        Assert.Equal([false, true, true], pages.Select(page => page.Contains("Fortsetzung", StringComparison.Ordinal)));
    }

    // The first pass tells no page it is the last, so the main layer is hidden there and the Column gives the stack no
    // height. The stamp waits for the settled pass, which shows the main layer (P2.17 review).
    [Fact]
    public void ALastPageMainLayerInAColumnItemGetsItsStamp()
    {
        var path = GeneratedFiles.Save(Plain(page => page.Content().Column(column =>
        {
            for (var line = 1; line <= 80; line++)
            {
                column.Item().Text($"Zeile {line}");
            }

            column.Item().Layers(layers =>
            {
                layers.Main().ShowWhen(info => info.IsLast).Text("Endsumme 100,00");
                layers.Layer().AlignRight().Text("geprüft");
            });
        })).ToBytes());

        var pages = Poppler.ExtractText(path).Split('\f')[..2];

        Assert.Equal([false, true], pages.Select(page => page.Contains("Endsumme", StringComparison.Ordinal)));
        Assert.Equal([false, true], pages.Select(page => page.Contains("geprüft", StringComparison.Ordinal)));
    }

    // A header whose main layer is hidden has no height, so its other layers are left out with it (P2.17 review).
    [Fact]
    public void AHiddenMainLayerInAHeaderTakesItsOtherLayersWithIt()
    {
        var path = GeneratedFiles.Save(Sample(
            _ => { },
            page => page.Header().Layers(layers =>
            {
                layers.Main().ShowWhen(info => info.IsFirst).Text("Briefkopf");
                layers.Layer().AlignRight().Text("ENTWURF");
            })).ToBytes());

        var pages = Poppler.ExtractText(path).Split('\f')[..3];

        Assert.Equal([true, false, false], pages.Select(page => page.Contains("Briefkopf", StringComparison.Ordinal)));
        Assert.Equal([true, false, false], pages.Select(page => page.Contains("ENTWURF", StringComparison.Ordinal)));
    }

    [Fact]
    public void TheMainLayerIsNamedMainInPaths()
    {
        var error = Assert.Throws<LayoutException>(() => Document.Create(document => document.Page(page =>
            page.Content().Layers(layers =>
            {
                layers.Layer().Text("Unten");
                layers.Main().Height(2000).Text("Zu hoch");
            }))).ToBytes());

        Assert.StartsWith("Page 1 > Content > Layers > Main", error.ElementPath, StringComparison.Ordinal);
    }

    [Fact]
    public void TheLayersAreStackedInTheOrderOfTheCalls()
    {
        var root = new ContainerSlot();
        root.Layers(layers =>
        {
            Put(layers.Layer(), new FixedBlock("Below", 50, 50, Red));
            Put(layers.Main(), new FixedBlock("Middle", 50, 50, Green));
            Put(layers.Layer(), new FixedBlock("Above", 50, 50, Grey));
        });

        var calls = ElementCanvas.Draw(Build(root), Space).Calls;

        Assert.Equal([Red, Green, Grey], calls.Select(call => call.Color));
    }

    // In a Column item, a background and a border around the stack draw once on each page part, at the main layer's height:
    // 37 lines of 20 pt, then 23. The border of 1 pt insets the background, so it is 493 pt wide.
    [Fact]
    public void ABackgroundAndABorderGoAroundTheWholeStack()
    {
        var root = new ContainerSlot();
        root.Column(column => column.Item().Border(1, Color.Black).Background(Color.FromRgb(255, 0, 0)).Layers(layers =>
        {
            Put(layers.Main(), new SplittingBlock("Lines", 100, 20, 60, Blue));
            Put(layers.Layer(), new FixedBlock("Mark", 10, 10, Grey));
        }));

        var pages = Generate(Build(root));

        Assert.Equal(["493 × 740", "493 × 460"], pages.Select(page => string.Join(", ", page.Where(call => call.Color == Red).Select(Box))));
        Assert.Equal([4, 4], pages.Select(page => page.Count(call => call.Color == Color.Black.ToDevice())));
    }

    [Fact]
    public void LayersWithoutAMainLayerThrow()
    {
        var error = Assert.Throws<ArgumentException>(() => new ContainerSlot().Layers(layers => layers.Layer()));

        Assert.StartsWith("Layers needs exactly one Main layer, and the callback made 0.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void LayersWithTwoMainLayersThrow()
    {
        var error = Assert.Throws<ArgumentException>(() => new ContainerSlot().Layers(layers =>
        {
            layers.Main();
            layers.Main();
        }));

        Assert.StartsWith("Layers needs exactly one Main layer, and the callback made 2.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ANullCallbackThrows() =>
        Assert.Equal("layers", Assert.Throws<ArgumentNullException>(() => new ContainerSlot().Layers(null!)).ParamName);

    /// <summary>A document of three pages of numbered lines as the main layer, with the layers <paramref name="over"/> adds.</summary>
    private static Document Sample(Action<LayersBuilder> over, Action<PageBuilder>? slots = null) => Plain(page =>
    {
        slots?.Invoke(page);
        page.Content().Layers(layers =>
        {
            layers.Main().Column(column =>
            {
                for (var line = 1; line <= 120; line++)
                {
                    column.Item().Text($"Zeile {line}");
                }
            });
            over(layers);
        });
    });

    /// <summary>A document of A4 pages with margins of 20 mm and Noto Sans at 10 pt, filled by <paramref name="fill"/>.</summary>
    private static Document Plain(Action<PageBuilder> fill) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Deterministic());
        document.Page(page =>
        {
            page.Size(PageSize.A4);
            page.Margin(20, Unit.Millimetre);
            page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10));
            fill(page);
        });
    });

    private static string Box(CanvasCall call) => string.Create(CultureInfo.InvariantCulture, $"{call.Width} × {call.Height}");

    private static void Put(IContainer container, Element element) => ((ContainerSlot)container).Set(new ElementNode(element));

    private static Element Build(ContainerSlot root) => root.Build(new BuildContext(new TextStyle(), new FontRegistry()));

    /// <summary>Each page's calls, with <paramref name="content"/> on pages of 595 × 842 with margins of 50.</summary>
    private static List<List<CanvasCall>> Generate(Element content)
    {
        var canvas = new RecordingCanvas();
        LayoutEngine.Generate([new PageSet(595, 842, new Margins(50, 50, 50, 50), null, null, content, null)], canvas);
        return [.. canvas.Pages.Select(page => page.Calls)];
    }

    private sealed class Numbered : IPageComponent
    {
        public void Compose(IContainer container, PageInfo page) =>
            container.Text(string.Create(CultureInfo.InvariantCulture, $"Seite {page.Number}"));
    }

    private sealed class Printed(string key) : IPageComponent
    {
        public void Compose(IContainer container, PageInfo page) =>
            container.Text(string.Create(CultureInfo.InvariantCulture, $"{key}={page.Tally(key)}"));
    }
}
