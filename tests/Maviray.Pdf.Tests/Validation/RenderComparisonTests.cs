using System.Runtime.CompilerServices;
using System.Text;

namespace Maviray.Pdf.Tests.Validation;

// The comparer (spec VR-04; P2.22 plan, ruling 2): a pixel differs when a channel moves by more than 8 levels, and two
// renders match when they have the same size and no pixel differs. Each change VR-04 lists is made in a one-page
// document here, and rendered by poppler and PDFium at 144 dpi, as the gate documents are: the comparer must catch it,
// and must match the same file rendered twice. At 72 dpi both renderers snap a thin fill's edges to whole pixels, and
// poppler a line's baseline, so half a point can draw no change at all (P2.22 log, Task 1).
public sealed class RenderComparisonTests
{
    private const string Sum = "Summe 1234";

    public static TheoryData<string> Renderers => ["poppler", "pdfium"];

    [Fact]
    public void IdenticalImagesMatch()
    {
        var difference = RenderComparison.Compare(Image(10, 10), Image(10, 10));

        Assert.Equal(new RenderDifference(true, 0, null), difference);
        Assert.True(difference.Matches);
    }

    [Fact]
    public void ADifferenceOfEightLevelsMatches() =>
        Assert.True(RenderComparison.Compare(Image(10, 10), Image(10, 10, (_, _) => (247, 255, 247))).Matches);

    // Two pixels differ: one by 9 levels in one channel, one by 255 in all three, so the box runs from the first to the last.
    [Fact]
    public void OneOfNineDoesnt()
    {
        var changed = Image(10, 10, (x, y) => (x, y) switch
        {
            (3, 4) => (255, 246, 255),
            (7, 6) => (0, 0, 0),
            _ => (255, 255, 255),
        });

        var difference = RenderComparison.Compare(Image(10, 10), changed);

        Assert.Equal(new RenderDifference(true, 2, (3, 4, 5, 3)), difference);
        Assert.False(difference.Matches);
    }

    [Fact]
    public void ImagesOfDifferentSizesDont()
    {
        var difference = RenderComparison.Compare(Image(10, 10), Image(10, 11));

        Assert.Equal(new RenderDifference(false, 0, null), difference);
        Assert.False(difference.Matches);
    }

    [Theory]
    [MemberData(nameof(Renderers))]
    public void TheSameFileRenderedTwiceMatches(string renderer)
    {
        var path = GeneratedFiles.Save(Page(page => page.Content().Text(Sum)).ToBytes(), name: $"{nameof(TheSameFileRenderedTwiceMatches)}-{renderer}");

        Assert.True(RenderComparison.Compare(Render(path, renderer), Render(path, renderer)).Matches);
    }

    [Theory]
    [MemberData(nameof(Renderers))]
    public void TextHalfAPointLowerDoesnt(string renderer) =>
        AssertCaught(renderer, Page(page => page.Content().Text(Sum)), Page(page => page.Content().PaddingTop(0.5).Text(Sum)));

    [Theory]
    [MemberData(nameof(Renderers))]
    public void AnotherGlyphDoesnt(string renderer) =>
        AssertCaught(renderer, Page(page => page.Content().Text(Sum)), Page(page => page.Content().Text("Summe 1235")));

    [Theory]
    [MemberData(nameof(Renderers))]
    public void AMissingGlyphDoesnt(string renderer) =>
        AssertCaught(renderer, Page(page => page.Content().Text(Sum)), Page(page => page.Content().Text("Summe 123")));

    [Theory]
    [MemberData(nameof(Renderers))]
    public void GreyTextDoesnt(string renderer) =>
        AssertCaught(renderer, Page(page => page.Content().Text(Sum)), Page(page => page.Content().Text(Sum), Color.FromHex("#555555")));

    [Theory]
    [MemberData(nameof(Renderers))]
    public void AWiderRuleDoesnt(string renderer) =>
        AssertCaught(renderer, Page(page => page.Content().Width(200).BorderBottom(1, Color.Black).Text(Sum)), Page(page => page.Content().Width(200).BorderBottom(1.5, Color.Black).Text(Sum)));

    [Theory]
    [MemberData(nameof(Renderers))]
    public void AnotherOpacityDoesnt(string renderer) =>
        AssertCaught(renderer, Filled(0.5), Filled(0.6));

    private static Document Filled(double opacity) =>
        Page(page => page.Content().Canvas(100, 50, canvas => canvas.Rectangle(10, 10, 60, 30).Fill(Color.FromHex("#FF0000"), opacity)));

    private static void AssertCaught(string renderer, Document before, Document after, [CallerMemberName] string name = "")
    {
        var first = GeneratedFiles.Save(before.ToBytes(), name: $"{name}-{renderer}-before");
        var second = GeneratedFiles.Save(after.ToBytes(), name: $"{name}-{renderer}-after");

        var difference = RenderComparison.Compare(Render(first, renderer), Render(second, renderer));

        Assert.True(difference.SameSize);
        Assert.False(difference.Matches, $"{renderer} drew no difference between {first} and {second}.");
    }

    private static PpmImage Render(string path, string renderer) =>
        renderer == "pdfium" ? Pdfium.RenderPage(path, 1, 144) : Poppler.RenderPage(path, 1, 144);

    /// <summary>An A4 page with margins of 20 mm and Noto Sans at 10 pt in <paramref name="color"/>, or black.</summary>
    private static Document Page(Action<PageBuilder> fill, Color? color = null) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(new FontRegistry().RegisterNotoSans()).Deterministic());
        document.Page(page =>
        {
            page.Size(PageSize.A4);
            page.Margin(20, Unit.Millimetre);
            page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10).FontColor(color ?? Color.Black));
            fill(page);
        });
    });

    /// <summary>A white image, or one whose pixels <paramref name="pixel"/> gives.</summary>
    private static PpmImage Image(int width, int height, Func<int, int, (int R, int G, int B)>? pixel = null)
    {
        var header = Encoding.ASCII.GetBytes($"P6\n{width} {height}\n255\n");
        var bytes = new byte[header.Length + (width * height * 3)];
        header.CopyTo(bytes, 0);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var (r, g, b) = pixel?.Invoke(x, y) ?? (255, 255, 255);
                var index = header.Length + (((y * width) + x) * 3);
                (bytes[index], bytes[index + 1], bytes[index + 2]) = ((byte)r, (byte)g, (byte)b);
            }
        }

        return PpmImage.Parse(bytes);
    }
}
