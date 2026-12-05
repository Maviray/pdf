using System.Text;
using System.Text.RegularExpressions;
using Maviray.Pdf.Fluent.Nodes;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Canvases in documents (spec VG-01 to VG-04; P2.21 plan, Task 3): A4 with margins of 20 mm, so a canvas in the content
// slot starts 56.69 pt from the top left. Pages are rendered at 72 dpi, one pixel to the point, and every file passes
// qpdf. Pixels are read well inside shapes, away from anti-aliased edges.
public sealed class CanvasDocumentTests
{
    private const double Origin = 56.6929;

    private static readonly Color Red = Color.FromHex("#FF0000");
    private static readonly Color Blue = Color.FromHex("#0000FF");

    [Fact]
    public void FillsStrokesAndDashesDraw()
    {
        var path = Save(Plain(page => page.Content().Canvas(200, 100, canvas =>
        {
            canvas.Rectangle(10, 10, 50, 30).Fill(Red);
            canvas.Line(10, 70, 190, 70).Stroke(Color.Black, 4).Dash(10, 10);
        })));

        var render = Poppler.RenderPage(path, 1, 72);
        AssertPixel(render, 35, 25, (255, 0, 0));
        AssertPixel(render, 15, 70, (0, 0, 0));
        AssertPixel(render, 25, 70, (255, 255, 255));
    }

    // Each shape draws in a graphics state of its own, so a dash, a cap or a join ends with its shape (P2.21 plan, ruling 6).
    [Fact]
    public void ADashDoesntCarryToTheNextShape()
    {
        var path = Save(Plain(page => page.Content().Canvas(200, 100, canvas =>
        {
            canvas.Line(10, 20, 190, 20).Stroke(Color.Black, 4).Dash(10, 10).Cap(LineCap.Round);
            canvas.Line(10, 60, 190, 60).Stroke(Color.Black, 4);
        })));

        var render = Poppler.RenderPage(path, 1, 72);
        AssertPixel(render, 25, 20, (255, 255, 255));
        AssertPixel(render, 25, 60, (0, 0, 0));
    }

    [Fact]
    public void TheCanvasClipsToItsBox()
    {
        var path = Save(Plain(page => page.Content().Canvas(200, 100, canvas => canvas.Rectangle(150, 10, 100, 30).Fill(Red))));

        var render = Poppler.RenderPage(path, 1, 72);
        AssertPixel(render, 190, 25, (255, 0, 0));
        AssertPixel(render, 205, 25, (255, 255, 255));
    }

    [Fact]
    public void OpacityBlends()
    {
        var path = Save(Plain(page => page.Content().Canvas(200, 100, canvas =>
        {
            canvas.Rectangle(10, 10, 60, 40).Fill(Red);
            canvas.Rectangle(30, 20, 60, 40).Fill(Blue, 0.5);
            canvas.Rectangle(110, 10, 40, 40).Fill(Red, 0.5);
            canvas.Rectangle(160, 10, 30, 30).Fill(Color.Black);
        })));

        var render = Poppler.RenderPage(path, 1, 72);
        AssertPixel(render, 50, 35, (128, 0, 128));
        AssertPixel(render, 80, 55, (128, 128, 255));
        AssertPixel(render, 130, 30, (255, 128, 128));
        AssertPixel(render, 175, 25, (0, 0, 0));
    }

    // Inside the stroke's inner half, the translucent red stroke lies over the blue fill (VG-03; P2.21 review).
    [Fact]
    public void AFillShowsThroughATranslucentStroke()
    {
        var path = Save(Plain(page => page.Content().Canvas(200, 100, canvas =>
            canvas.Rectangle(20, 20, 100, 60).Fill(Blue).Stroke(Red, 20, 0.5))));

        var render = Poppler.RenderPage(path, 1, 72);
        AssertPixel(render, 25, 50, (128, 0, 128));
        AssertPixel(render, 15, 50, (255, 128, 128));
        AssertPixel(render, 70, 50, (0, 0, 255));
    }

    [Fact]
    public void ClipsNest()
    {
        var path = Save(Plain(page => page.Content().Canvas(200, 100, canvas =>
        {
            canvas.Clip(
                outer => outer.Rectangle(10, 10, 50, 80),
                clipped => clipped.Clip(inner => inner.Ellipse(20, 20, 60, 60), drawn => drawn.Rectangle(0, 0, 200, 100).Fill(Red)));
            canvas.Rectangle(150, 10, 30, 30).Fill(Blue);
        })));

        var render = Poppler.RenderPage(path, 1, 72);
        AssertPixel(render, 40, 50, (255, 0, 0));
        AssertPixel(render, 70, 50, (255, 255, 255));
        AssertPixel(render, 15, 50, (255, 255, 255));
        AssertPixel(render, 165, 25, (0, 0, 255));
    }

    [Fact]
    public void AMillimetreCanvas()
    {
        var path = Save(Plain(page => page.Content().Canvas(60, 20, Unit.Millimetre, canvas => canvas.Rectangle(0, 0, 60, 20).Fill(Red))));

        var render = Poppler.RenderPage(path, 1, 72);
        AssertPixel(render, 168, 55, (255, 0, 0));
        AssertPixel(render, 172, 30, (255, 255, 255));
        AssertPixel(render, 100, 58, (255, 255, 255));
    }

    [Fact]
    public void ShapesWithNothingToDrawAreAccepted() =>
        Save(Plain(page => page.Content().Canvas(100, 100, canvas =>
        {
            canvas.Rectangle(0, 0, 0, 0).Fill(Red);
            canvas.Ellipse(10, 10, 0, 0).Stroke(Color.Black);
            canvas.Path(p => p.Arc(50, 50, 10, 10, 0, 0)).Stroke(Color.Black);
            canvas.Path(p => p.MoveTo(5, 5)).Fill(Red);
            canvas.Line(0, 0, 10, 10).Fill(Red);
        })));

    [Fact]
    public void APdfADocumentWithOpacityPassesVeraPdf()
    {
        var png = new TestPngBuilder(4, 4, 6, 8).Pixels([.. Enumerable.Range(0, 64).Select(i => (ushort)(i * 4))]).Build();
        var path = Save(Plain(
            page => page.Content().Column(column =>
            {
                column.Item().Canvas(100, 50, canvas => canvas.Ellipse(0, 0, 100, 50).Fill(Blue, 0.4).Stroke(Color.Black, 2, 0.6));
                column.Item().Width(40).Image(png);
            }),
            PdfConformance.PdfA2b));

        VeraPdf.Check(path, "2b");
        Assert.Equal(1, Regex.Count(Encoding.Latin1.GetString(File.ReadAllBytes(path)), "/Group <<"));
    }

    [Fact]
    public void AHeaderCanvasWithOpacityListsItsStateOnEveryPage()
    {
        byte[] Make() => Plain(page =>
        {
            page.Header().Canvas(100, 20, canvas => canvas.Rectangle(0, 0, 100, 20).Fill(Red, 0.5));
            page.Content().Column(column =>
            {
                for (var line = 1; line <= 150; line++)
                {
                    column.Item().Text($"Zeile {line}");
                }
            });
        }).ToBytes();

        var first = Make();

        Assert.Equal(first, Make());
        var pages = Regex.Matches(Encoding.Latin1.GetString(first), "/Type /Page /Parent [^\n]*").Select(page => page.Value).ToList();
        Assert.Equal(3, pages.Count);
        Assert.All(pages, page => Assert.Contains("/ExtGState <</GS1 <</Type /ExtGState /ca 0.5 /CA 1>>>>", page, StringComparison.Ordinal));
        Qpdf.Check(GeneratedFiles.Save(first));
    }

    [Fact]
    public void TheChecksAtTheCall()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ContainerSlot().Canvas(0, 10, _ => { }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ContainerSlot().Canvas(10, double.NaN, _ => { }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ContainerSlot().Canvas(10, 10, (Unit)9, _ => { }));
        Assert.Throws<ArgumentNullException>(() => new ContainerSlot().Canvas(10, 10, null!));
        Assert.Throws<ArgumentException>(() => new ContainerSlot().Canvas(10, 10, canvas => canvas.Rectangle(0, 0, 5, 5)));
    }

    private static void AssertPixel(PpmImage render, double x, double y, (int R, int G, int B) expected)
    {
        var (r, g, b) = render.GetPixel((int)(Origin + x), (int)(Origin + y));
        Assert.True(
            Math.Abs(r - expected.R) <= 2 && Math.Abs(g - expected.G) <= 2 && Math.Abs(b - expected.B) <= 2,
            $"At ({x}, {y}) the pixel is ({r}, {g}, {b}), not {expected}.");
    }

    private static string Save(Document document, [System.Runtime.CompilerServices.CallerMemberName] string name = "")
    {
        var path = GeneratedFiles.Save(document.ToBytes(), name: name);
        Qpdf.Check(path);
        return path;
    }

    /// <summary>A document of A4 pages with margins of 20 mm and Noto Sans at 10 pt, filled by <paramref name="fill"/>.</summary>
    private static Document Plain(Action<PageBuilder> fill, PdfConformance? conformance = null) => Document.Create(document =>
    {
        document.Settings(settings =>
        {
            settings.Fonts(new FontRegistry().RegisterNotoSans()).Deterministic();
            if (conformance is { } level)
            {
                settings.Conformance(level);
            }
        });
        document.Page(page =>
        {
            page.Size(PageSize.A4);
            page.Margin(20, Unit.Millimetre);
            page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10));
            fill(page);
        });
    });
}
