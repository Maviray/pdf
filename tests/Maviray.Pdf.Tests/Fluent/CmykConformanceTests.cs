using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// PDF/A refuses a CMYK colour where it is drawn (spec CM-03; P4.3 plan, Task 3): a LayoutException from the render pass,
// with the page, the element's path and the colour. The pages are 300 x 200 with 20 pt margins, in Noto Sans.
public sealed class CmykConformanceTests
{
    private const string Reason =
        "PDF/A doesn't allow the CMYK colour cmyk(0, 100, 100, 0): it needs the document's colours in RGB, to match its sRGB profile. "
        + "Use an RGB colour, or leave the conformance unset.";

    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();
    private static readonly Color CmykRed = Color.FromCmyk(0, 100, 100, 0);

    public static TheoryData<string, string> PlacesAndPaths() => new()
    {
        { "text", "Page 1 > Content > Text" },
        { "spanbg", "Page 1 > Content > Text" },
        { "underline", "Page 1 > Content > Text" },
        { "strike", "Page 1 > Content > Text" },
        { "background", "Page 1 > Content > Background" },
        { "border", "Page 1 > Content > Border" },
        { "hline", "Page 1 > Content > HorizontalLine" },
        { "vline", "Page 1 > Content > VerticalLine" },
        { "canvasfill", "Page 1 > Content > Canvas" },
        { "canvasstroke", "Page 1 > Content > Canvas" },
        { "shadow", "Page 1 > Content > Shadow" },
        { "page", "Page 1" },
    };

    public static TheoryData<string> NotDrawn() => new("underline off", "past MaxLines");

    public static TheoryData<string> Places() => new(ColourPlaces.Names);

    [Theory]
    [MemberData(nameof(PlacesAndPaths))]
    public void EachPlaceACmykColourIsDrawnIsRefused(string place, string path)
    {
        var error = Refused(PdfConformance.PdfA2b, page => ColourPlaces.Compose(page, place, CmykRed));

        Assert.Equal($"{path}: {Reason}", error.Message);
        Assert.Equal(path, error.ElementPath);
    }

    [Fact]
    public void PdfA3bRefusesItToo()
    {
        var error = Refused(PdfConformance.PdfA3b, page => ColourPlaces.Compose(page, "background", CmykRed));

        Assert.Equal($"Page 1 > Content > Background: {Reason}", error.Message);
    }

    [Fact]
    public void TheRefusalNamesThePageThatDrawsIt()
    {
        var error = Refused(PdfConformance.PdfA2b, page => page.Content().Column(column =>
        {
            column.Item().Text("Ink");
            column.Item().PageBreak();
            ColourPlaces.Draw(column.Item(), "background", CmykRed);
        }));

        Assert.Equal($"Page 2 > Content > Column > Item 3 > Background: {Reason}", error.Message);
    }

    // P4.3 Review Focus 5: Columns draw their child quietly to measure it, then for real, and the real draw refuses it.
    [Fact]
    public void ACmykColourInColumnsIsRefusedWithItsPath()
    {
        var error = Refused(PdfConformance.PdfA2b, page => ColourPlaces.Draw(page.Content().Columns(2), "background", CmykRed));

        Assert.Equal($"Page 1 > Content > Columns > Background: {Reason}", error.Message);
    }

    // P4.3 Review Focus 4: an underline's colour with the underline turned off, and a span on a line past MaxLines, aren't
    // drawn, so they aren't refused.
    [Theory]
    [MemberData(nameof(NotDrawn))]
    public void AColourThatIsntDrawnIsntRefused(string place)
    {
        var path = Save(PdfConformance.PdfA2b, page =>
        {
            if (place == "underline off")
            {
                page.Content().Text("Ink").Underline(TextLineStyle.Solid, CmykRed).Underline(false);
            }
            else
            {
                page.Content().Width(60).Text(text =>
                {
                    text.MaxLines(1);
                    text.Span("One line. Two lines. ");
                    text.Span("Three lines.").FontColor(CmykRed).BackgroundColor(CmykRed).Underline(TextLineStyle.Solid, CmykRed);
                });
            }
        }, place.Replace(' ', '-'));

        VeraPdf.Check(path, "2b");
    }

    [Theory]
    [MemberData(nameof(Places))]
    public void RgbColoursPassAsBefore(string place)
    {
        var path = Save(PdfConformance.PdfA2b, page => ColourPlaces.Compose(page, place, Color.FromRgb(255, 0, 0)), $"Rgb-{place}");

        VeraPdf.Check(path, "2b");
    }

    private static LayoutException Refused(PdfConformance conformance, Action<PageBuilder> compose) =>
        Assert.Throws<LayoutException>(() => Make(conformance, compose).ToBytes());

    private static string Save(PdfConformance conformance, Action<PageBuilder> compose, string name) =>
        GeneratedFiles.Save(Make(conformance, compose).ToBytes(), name: name);

    private static Document Make(PdfConformance conformance, Action<PageBuilder> compose) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Deterministic().Conformance(conformance));
        document.Page(page =>
        {
            page.Size(300, 200).Margin(20);
            page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10));
            compose(page);
        });
    });
}
