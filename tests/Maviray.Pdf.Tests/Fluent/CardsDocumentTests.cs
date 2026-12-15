using System.Security.Cryptography;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Rounded and shadowed cards in PDF/A-2b (spec DC-01 and DC-02; P3.19 plan, Task 5): A5 with 30 pt margins, deterministic
// and compressed as by default, with a Column of 30 pt spacing. The first card is 360 x 60 at (30, 30), with a shadow of
// blur 6 moved 4 pt down, at 0.5. Pages are rendered at 144 dpi, two pixels to the point.
public sealed class CardsDocumentTests
{
    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();
    private static readonly Color Black = Color.FromHex("#000000");
    private static readonly Color Red = Color.FromHex("#CC0000");
    private static readonly Color Blue = Color.FromHex("#0000CC");
    private static readonly Color Grey = Color.FromHex("#D0D0D0");
    private static readonly Color Pale = Color.FromHex("#E8F0FE");

    [Fact]
    public void TheCardsPassPdfA2b()
    {
        var seen = new List<Diagnostic>();
        var path = GeneratedFiles.Save(Cards(seen.Add).ToBytes());

        Qpdf.Check(path);
        Assert.Empty(seen);
        VeraPdf.Check(path, "2b");
    }

    // 2 pt below the card is 2 pt inside the shadow's edge, where the blur leaves about three quarters of it, at half
    // opacity. 16 pt below is more than four standard deviations outside it. The card covers the shadow under it.
    [Fact]
    public void TheShadowsRenderSoftInBothRenderers()
    {
        var path = GeneratedFiles.Save(Cards().ToBytes());

        (string Name, PpmImage Render)[] renders =
        [
            ("PDFium", Pdfium.RenderPage(path, 1, Renders.Resolution)),
            ("poppler", Poppler.RenderPage(path, 1, Renders.Resolution)),
        ];
        foreach (var (name, render) in renders)
        {
            AssertPixel(name, render, 210, 92, 130, 190);
            AssertPixel(name, render, 210, 106, 250, 255);
            AssertPixel(name, render, 210, 60, 250, 255);
        }
    }

    [Fact]
    public void TheCardsHaveTheSameBytesEverywhere()
    {
        var bytes = Cards().ToBytes();

        DevelopmentBuild.SkipUnless();
        Assert.Equal("9c8b2fc4a20cf9870afc2dcbaa1f44adb7ae7903e56bc843567e9d2db90393ee", Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    // Each channel of the pixel at (x, y) pt from low to high.
    private static void AssertPixel(string renderer, PpmImage render, double x, double y, int low, int high)
    {
        var (r, g, b) = render.GetPixel((int)(2 * x), (int)(2 * y));
        Assert.True(
            r >= low && r <= high && g >= low && g <= high && b >= low && b <= high,
            $"In {renderer}'s render, ({x}, {y}) is ({r}, {g}, {b}), not each from {low} to {high}.");
    }

    private static Document Cards(Action<Diagnostic>? onDiagnostic = null) => Document.Create(document =>
    {
        document.Settings(settings =>
        {
            settings.Fonts(Fonts).Deterministic().Conformance(PdfConformance.PdfA2b);
            if (onDiagnostic is not null)
            {
                settings.OnDiagnostic(onDiagnostic);
            }
        });
        document.Page(page =>
        {
            page.Size(PageSize.A5);
            page.Margin(30);
            page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10));
            page.Content().Column(column =>
            {
                column.Spacing(30);
                column.Item().Height(60).Shadow(Black, 6, offsetY: 4, opacity: 0.5).CornerRadius(8).Background(Color.White)
                    .Padding(10).Text("A card with a soft shadow");
                column.Item().CornerRadius(12).BorderLeft(6, Blue).Border(1, Grey).Background(Pale).Padding(10)
                    .Text("A rounded card whose left band tapers into its corners, inside a thin grey border.");
                column.Item().Width(160).CornerRadius(16).Image(TestImages.Bytes("rgb.jpg"));
                column.Item().Row(row =>
                {
                    row.Spacing(30);
                    row.Flex().Height(50).Shadow(Red, 0, 4, 4).Background(Pale);
                    row.Flex().Height(50).Shadow(Blue, 4, spread: 3, opacity: 0.5).CornerRadius(6).Background(Color.White);
                    row.Flex().Height(50).Shadow(Black, 3, spread: -2).Background(Color.White);
                });
                column.Item().Shadow(Black, 6, offsetY: 3, opacity: 0.4).CornerRadius(10).Border(1, Grey).Background(Color.White)
                    .Padding(10).Column(lines =>
                    {
                        for (var line = 1; line <= 16; line++)
                        {
                            lines.Item().Text($"Line {line} of a rounded, shadowed card that runs over the page break.");
                        }
                    });
            });
        });
    });
}
