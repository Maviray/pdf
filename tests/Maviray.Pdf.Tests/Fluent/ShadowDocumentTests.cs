using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Maviray.Pdf.Fluent.Nodes;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Shadows in documents (spec DC-02; P3.19 plan, Task 4). The page is 600 x 800 with 50 pt margins, and the card is a
// Column item of 100 x 40 at (50, 50), with the shadow, then a red background, unless a test says otherwise. The files
// aren't compressed, so their content can be read as text. Boxes are compared within 0.5 pt (RG-02).
public sealed class ShadowDocumentTests
{
    private const string TransparencyGroup = "/Group <</Type /Group /S /Transparency /CS /DeviceRGB>>";

    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();
    private static readonly Color Black = Color.FromHex("#000000");
    private static readonly Color Red = Color.FromHex("#CC0000");
    private static readonly Color Blue = Color.FromHex("#0000CC");

    // The shape is the card's box moved 5 pt right and down, and it is drawn before the card.
    [Fact]
    public void ASharpShadowIsAVectorFillUnderTheCard()
    {
        var path = Save(column => Card(Box(column).Shadow(Black, 0, 5, 5, opacity: 0.5)));
        var file = Latin1(path);

        var shadow = file.IndexOf("55 745 m\n155 745 l\n155 705 l\n55 705 l\n55 745 l\nh\nf\n", StringComparison.Ordinal);
        Assert.InRange(shadow, 0, file.IndexOf("50 710 100 40 re", StringComparison.Ordinal));
        Assert.Contains(TransparencyGroup, file, StringComparison.Ordinal);
        Assert.Empty(Poppler.ListImages(path));
    }

    // The mask covers the shape and 9 pt around it, at 4 pixels a point.
    [Fact]
    public void ABlurredShadowIsAnImageThroughAGreyscaleMask()
    {
        var path = Save(column => Card(Box(column).Shadow(Black, 6, offsetY: 2, opacity: 0.3)));
        var file = Latin1(path);

        var images = Poppler.ListImages(path);
        Assert.Equal(2, images.Count);
        var image = Assert.Single(images, image => image.Type == "image");
        var mask = Assert.Single(images, image => image.Type == "smask");
        Assert.Equal((472, 232, "index", 1), (image.Width, image.Height, image.Color, image.BitsPerComponent));
        Assert.Equal((472, 232, "gray", 8), (mask.Width, mask.Height, mask.Color, mask.BitsPerComponent));
        var drawn = Assert.Single(Pdfium.Objects(path, 1), item => item.Kind == "image");
        AssertBox((41, 699, 159, 757), (drawn.Left, drawn.Bottom, drawn.Right, drawn.Top));
        Assert.Contains(TransparencyGroup, file, StringComparison.Ordinal);
        Assert.Contains("/ca 0.3", file, StringComparison.Ordinal);
    }

    // The card is 200 x 100 with corners of 20, so the shape's first point is 20 pt right of its corner.
    [Fact]
    public void AShadowFollowsItsCornerRadiusAndSpread()
    {
        var rounded = Latin1(Save(column => Wide(column).Shadow(Black, 0, 10, 10).CornerRadius(20).Background(Red), "Rounded"));
        var spread = Latin1(Save(column => Wide(column).Shadow(Black, 0, 10, 10, spread: 5).CornerRadius(20).Background(Red), "Spread"));

        Assert.Contains("80 740 m\n", rounded, StringComparison.Ordinal);
        Assert.Contains("80 745 m\n", spread, StringComparison.Ordinal);
    }

    // Two shadows nest to cast two, and both find the corners inside them.
    [Fact]
    public void AShadowFindsTheCornerRadiusThroughAnotherShadow()
    {
        var file = Latin1(Save(column => Wide(column).Shadow(Black, 0, 10, 10).Shadow(Blue, 0, -10, -10).CornerRadius(20).Background(Red)));

        Assert.Contains("80 740 m\n", file, StringComparison.Ordinal);
        Assert.Contains("60 760 m\n", file, StringComparison.Ordinal);
    }

    // Review: a card that doesn't stretch is its child's height, 40 of the item's 100, and its shadows follow it, through
    // each other and a CornerRadius. A border of 2 makes the card 44 tall, so a radius of 30 is fitted to 22.
    [Fact]
    public void AShadowFollowsACardThatDoesntStretch()
    {
        var background = Latin1(Save(column => Wide(column).Shadow(Black, 0, 10, 10).Background(Red, stretch: false).Height(40), "Background"));
        var border = Latin1(Save(
            column => Wide(column).Shadow(Blue, 0, 10, 10).Shadow(Black, 0, 10, 10).CornerRadius(30).Border(2, Red, stretch: false).Height(40),
            "Border"));

        Assert.Contains("60 740 m\n260 740 l\n260 700 l\n60 700 l\n60 740 l\nh\nf\n", background, StringComparison.Ordinal);
        Assert.Equal((2, 2), (Regex.Count(border, "\n82 740 m\n"), Regex.Count(border, "\n82 696 l\n")));
    }

    // Ruling 11: a literal 0 converts to Unit too, and the overload of offsets takes it.
    [Fact]
    public void ALiteralZeroOffsetIsAnOffset()
    {
        var file = Latin1(Save(column => Card(Box(column).Shadow(Black, 0, 0, 2))));

        Assert.Contains("50 748 m\n", file, StringComparison.Ordinal);
    }

    // Review Focus 5: one mask, and one image for each colour, however many cards and pages draw them. pdfimages lists a
    // soft mask under its image's object, so the mask is counted in the file: one grey image, which both images name.
    [Fact]
    public void EqualShadowsShareOneMask()
    {
        var path = Save(column =>
        {
            for (var page = 0; page < 20; page++)
            {
                for (var card = 0; card < 3; card++)
                {
                    Card(Box(column).Shadow(Black, 6, offsetY: 2));
                }

                Card(Box(column).Shadow(Blue, 6, offsetY: 2));
                if (page < 19)
                {
                    column.Item().PageBreak();
                }
            }
        });

        var images = Poppler.ListImages(path);
        var colours = images.Where(image => image.Type == "image").ToList();
        Assert.Equal(20, images.Max(image => image.Page));
        Assert.Equal(80, images.Count(image => image.Type == "smask"));
        Assert.Equal((80, 2), (colours.Count, colours.Select(image => image.Object).Distinct().Count()));

        var file = Latin1(path);
        var masks = Regex.Matches(file, @"/SMask (\d+) 0 R").Select(match => match.Groups[1].Value).ToList();
        Assert.Equal(1, Regex.Count(file, "/ColorSpace /DeviceGray"));
        Assert.Equal(2, masks.Count);
        Assert.Single(masks.Distinct());
    }

    // P4.3 Review Focus 3: the bytes are 30, 70, 0 and 100 percent of 255, so 76.5 and 178.5 round away from zero to 77
    // and 179 (spec CM-02).
    [Fact]
    public void ABlurredCmykShadowIsAnIndexedCmykImage()
    {
        var path = Save(column => Card(Box(column).Shadow(Color.FromCmyk(30, 70, 0, 100), 6)));

        Assert.Contains("/ColorSpace [/Indexed /DeviceCMYK 0 <4DB300FF>]", Latin1(path), StringComparison.Ordinal);
        Assert.Equal("index", Assert.Single(Poppler.ListImages(path), image => image.Type == "image").Color);
    }

    // Shadows of one mask and one colour share an image, in CMYK too, and CMYK black isn't RGB black: three images of one
    // mask for five cards.
    [Fact]
    public void CmykShadowsShareImagesByColour()
    {
        var path = Save(column =>
        {
            for (var card = 0; card < 3; card++)
            {
                Card(Box(column).Shadow(Color.FromCmyk(30, 70, 0, 100), 6, offsetY: 2));
            }

            Card(Box(column).Shadow(Color.FromCmyk(0, 0, 0, 100), 6, offsetY: 2));
            Card(Box(column).Shadow(Black, 6, offsetY: 2));
        });

        var colours = Poppler.ListImages(path).Where(image => image.Type == "image").ToList();
        Assert.Equal((5, 3), (colours.Count, colours.Select(image => image.Object).Distinct().Count()));

        var file = Latin1(path);
        var masks = Regex.Matches(file, @"/SMask (\d+) 0 R").Select(match => match.Groups[1].Value).ToList();
        Assert.Equal(1, Regex.Count(file, "/ColorSpace /DeviceGray"));
        Assert.Equal(3, masks.Count);
        Assert.Single(masks.Distinct());
    }

    // Review Focus 3: the image's box turned 30 degrees about the card's centre.
    [Fact]
    public void AShadowInARotationTurnsWithIt()
    {
        var path = Save(column => Card(Box(column).Rotate(30).Shadow(Black, 6, offsetY: 2)));

        var drawn = Assert.Single(Pdfium.Objects(path, 1), item => item.Kind == "image");
        AssertBox((33.4045, 673.6532, 164.5955, 782.8827), (drawn.Left, drawn.Bottom, drawn.Right, drawn.Top));
    }

    // Review Focus 3: a shadow takes no space, so the link covers the card, not its blur.
    [Fact]
    public void ALinkAroundAShadowedCardCoversTheCard()
    {
        var path = Save(column => Card(Box(column).Hyperlink("https://example.com/").Shadow(Black, 6, offsetY: 2)));

        var link = Assert.Single(PdfNavigation.Links(path));
        AssertBox((50, 710, 150, 750), (link.Left, link.Bottom, link.Right, link.Top));
    }

    // Review Focus 4: the mask gets fewer pixels a point, rather than failing.
    [Fact]
    public void AVeryLargeShadowSaves()
    {
        var path = Save(column => Card(Box(column).Shadow(Black, 3000, spread: 5000)));

        var mask = Assert.Single(Poppler.ListImages(path), image => image.Type == "smask");
        Assert.InRange(mask.Width, 1, 2048);
        Assert.InRange(mask.Height, 1, 2048);
        Assert.InRange(mask.Width * mask.Height, 1, 4_194_304);
    }

    // Review minor 1: a blur or spread past 14,400 points, the largest page side PDF/A allows, is refused at the call.
    // Before, a blur of 3e38 or a spread of 2e38 passed it, and the mask's box failed when the file was written.
    [Fact]
    public void ABlurOrSpreadPastTheLargestPageIsRefused()
    {
        Assert.Equal("blur", Refused(root => root.Shadow(Black, 3e38)));
        Assert.Equal("blur", Refused(root => root.Shadow(Black, 14_400.01)));
        Assert.Equal("blur", Refused(root => root.Shadow(Black, 201, Unit.Inch)));
        Assert.Equal("spread", Refused(root => root.Shadow(Black, 6, spread: 2e38)));
        Assert.Equal("spread", Refused(root => root.Shadow(Black, 6, spread: -14_400.01)));
    }

    // At the limits, and with offsets as far as a PDF number reaches, every number of the shape and the mask is written.
    [Fact]
    public void AShadowAtItsLimitsSaves()
    {
        var path = Save(column =>
        {
            Card(Box(column).Shadow(Black, 14_400, float.MaxValue, -float.MaxValue, 14_400));
            Card(Box(column).Shadow(Black, 0, -float.MaxValue, float.MaxValue, 14_400));
        });

        Assert.Single(Poppler.ListImages(path), image => image.Type == "smask");
    }

    [Fact]
    public void TheArgumentsAreChecked()
    {
        Assert.Equal("blur", Refused(root => root.Shadow(Black, -1)));
        Assert.Equal("blur", Refused(root => root.Shadow(Black, double.NaN)));
        Assert.Equal("blur", Refused(root => root.Shadow(Black, 3.5E+38)));
        Assert.Equal("offsetX", Refused(root => root.Shadow(Black, 6, offsetX: double.PositiveInfinity)));
        Assert.Equal("offsetY", Refused(root => root.Shadow(Black, 6, offsetY: double.NaN)));
        Assert.Equal("spread", Refused(root => root.Shadow(Black, 6, spread: double.NegativeInfinity)));
        Assert.Equal("opacity", Refused(root => root.Shadow(Black, 6, opacity: -0.1)));
        Assert.Equal("opacity", Refused(root => root.Shadow(Black, 6, opacity: 1.1)));
        Assert.Equal("opacity", Refused(root => root.Shadow(Black, 6, opacity: double.NaN)));
        Assert.Equal("unit", Refused(root => root.Shadow(Black, 6, (Unit)99)));

        Assert.NotNull(new ContainerSlot().Shadow(Black, 2, Unit.Millimetre, 1, 1, 0.5, 0.5));
    }

    private static string Refused(Action<IContainer> call) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => call(new ContainerSlot())).ParamName!;

    private static void AssertBox(
        (double Left, double Bottom, double Right, double Top) expected,
        (double Left, double Bottom, double Right, double Top) actual)
    {
        Assert.Equal(expected.Left, actual.Left, 0.5);
        Assert.Equal(expected.Bottom, actual.Bottom, 0.5);
        Assert.Equal(expected.Right, actual.Right, 0.5);
        Assert.Equal(expected.Top, actual.Top, 0.5);
    }

    private static IContainer Box(ColumnBuilder column) => column.Item().Width(100).Height(40);

    private static IContainer Wide(ColumnBuilder column) => column.Item().Width(200).Height(100);

    private static void Card(IContainer container) => container.Background(Red).Height(40);

    private static string Latin1(string path) => Encoding.Latin1.GetString(File.ReadAllBytes(path));

    private static string Save(Action<ColumnBuilder> compose, string? suffix = null, [System.Runtime.CompilerServices.CallerMemberName] string name = "")
    {
        var path = GeneratedFiles.Save(Sample(compose).ToBytes(), name: suffix is null ? name : $"{name}-{suffix}");
        Qpdf.Check(path);
        return path;
    }

    private static Document Sample(Action<ColumnBuilder> compose) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Deterministic().Compression(CompressionLevel.NoCompression));
        document.Page(page =>
        {
            page.Size(600, 800).Margin(50);
            page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10));
            page.Content().Column(compose);
        });
    });
}
