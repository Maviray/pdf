using System.IO.Compression;
using System.Text;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// CMYK colours in documents (spec CM-02; P4.3 plan, Task 2). The pages are 300 x 200 with 20 pt margins, in Noto Sans, and
// the files aren't compressed. A page's content is read through qpdf, and a file's objects as Latin-1 text.
public sealed class CmykColorDocumentTests
{
    private const string TransparencyGroup = "/Group <</Type /Group /S /Transparency /CS /DeviceRGB>>";

    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();
    private static readonly Color CmykRed = Color.FromCmyk(0, 100, 100, 0);
    private static readonly Color RgbRed = Color.FromRgb(255, 0, 0);

    public static TheoryData<string> Places() => new(ColourPlaces.Names);

    // The CMYK document has the RGB one's content, with k for rg and K for RG.
    [Theory]
    [MemberData(nameof(Places))]
    public void EachColourIsWrittenWhereItsRgbTwinIs(string place)
    {
        var rgb = PdfContent.Page(Save(page => ColourPlaces.Compose(page, place, RgbRed), $"Twin-{place}-rgb"), 1);
        var cmyk = PdfContent.Page(Save(page => ColourPlaces.Compose(page, place, CmykRed), $"Twin-{place}-cmyk"), 1);

        Assert.True(
            cmyk.Contains("0 1 1 0 k\n", StringComparison.Ordinal) || cmyk.Contains("0 1 1 0 K\n", StringComparison.Ordinal),
            $"The {place} isn't painted in CMYK:\n{cmyk}");
        Assert.Equal(
            rgb.Replace("1 0 0 rg\n", "0 1 1 0 k\n", StringComparison.Ordinal).Replace("1 0 0 RG\n", "0 1 1 0 K\n", StringComparison.Ordinal),
            cmyk);
    }

    [Fact]
    public void SolidBlackInkIsZeroZeroZeroOne()
    {
        var content = PdfContent.Page(Save(page => page.Content().Background(Color.FromCmyk(0, 0, 0, 100)).Height(20)), 1);

        Assert.Contains("0 0 0 1 k\n", content, StringComparison.Ordinal);
    }

    // Each value divided by 100 is written by D-03's rule: four decimals, a half away from zero, and never -0.
    [Fact]
    public void TheValuesAreWrittenByTheWritersRule()
    {
        var content = PdfContent.Page(Save(page => page.Content().Background(Color.FromCmyk(33.33333, 12.345, 0.004, 99.99999)).Height(20)), 1);

        Assert.Contains("0.3333 0.1235 0 1 k\n", content, StringComparison.Ordinal);
    }

    // A CMYK colour at an opacity still blends in RGB (CM-02, IM-07).
    [Fact]
    public void BlendingStaysInRgb()
    {
        var file = Latin1(Save(page => ColourPlaces.Compose(page, "canvasfill", CmykRed)));

        Assert.Contains("/ca 0.5", file, StringComparison.Ordinal);
        Assert.Contains(TransparencyGroup, file, StringComparison.Ordinal);
    }

    // The twelve places and a blurred shadow, in one document, with and without object streams.
    [Fact]
    public void ACmykDocumentPassesQpdf()
    {
        foreach (var objectStreams in new[] { false, true })
        {
            var bytes = Document.Create(document =>
            {
                document.Settings(settings => settings.Fonts(Fonts).Deterministic().ObjectStreams(objectStreams));
                document.Page(page =>
                {
                    page.Size(300, 600).Margin(20).Background(CmykRed);
                    page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10));
                    page.Content().Column(column =>
                    {
                        foreach (var place in ColourPlaces.Names.Where(place => place != "page"))
                        {
                            ColourPlaces.Draw(column.Item().Height(24), place, CmykRed);
                        }

                        column.Item().Shadow(CmykRed, 6, offsetY: 2).Background(Color.White).Height(20);
                    });
                });
            }).ToBytes();

            Qpdf.Check(GeneratedFiles.Save(bytes, name: objectStreams ? "AllPlaces-objectstreams" : "AllPlaces"));
        }
    }

    private static string Latin1(string path) => Encoding.Latin1.GetString(File.ReadAllBytes(path));

    private static string Save(Action<PageBuilder> compose, string? name = null, [System.Runtime.CompilerServices.CallerMemberName] string test = "")
    {
        var bytes = Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Deterministic().Compression(CompressionLevel.NoCompression));
            document.Page(page =>
            {
                page.Size(300, 200).Margin(20);
                page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10));
                compose(page);
            });
        }).ToBytes();
        var path = GeneratedFiles.Save(bytes, name: name ?? test);
        Qpdf.Check(path);
        return path;
    }
}
