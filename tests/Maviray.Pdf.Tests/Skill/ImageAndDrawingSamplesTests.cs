using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Skill;

// The samples of the skill's page on images, drawing and colours, and what the page says about them.
public sealed class ImageAndDrawingSamplesTests
{
    [Fact]
    public void AnImageIsAsWideAsItsSpace()
    {
        var (logoPath, photoPath) = (TestImages.FilePath("rgb.jpg"), TestImages.FilePath("landscape-444.jpg"));

        // skill begin: image
        var logo = File.ReadAllBytes(logoPath);
        var photo = File.ReadAllBytes(photoPath);

        var flyer = Document.Create(document => document.Page(page =>
        {
            page.Size(PageSize.A5);
            page.Margin(40);
            page.Header().Row(row =>
            {
                row.Flex().Text("Example Ltd").FontSize(20);
                row.Fixed(120).Image(logo);
            });
            page.Content().PaddingTop(20).Height(150).AlignCenter().Image(photo, ImageFit.Contain);
        }));
        // skill end: image

        FontRegistry.Default.RegisterNotoSans();
        var path = GeneratedFiles.Save(flyer.ToBytes());
        Qpdf.Check(path);
        var images = Poppler.ListImages(path);
        // 48 pixels on 120 points, and 360 pixels, the photo's height, on 150.
        Assert.Equal([(48, 29), (480, 173)], images.Select(image => (image.Width, image.XPpi)).Order());
    }

    [Fact]
    public void TheAddOnFormatsAreImagesToo()
    {
        var (photoPath, stampPath) = (TestImages.FilePath("sampler-lossy.webp"), TestImages.FilePath("texture.gif"));

        var path = SampleDocument.SaveContent(container =>
        {
            // skill begin: image-formats
            ImageFormats.Register();

            container.Column(column =>
            {
                column.Item().Width(160).Image(photoPath);
                column.Item().Width(61).Image(stampPath);
            });
            // skill end: image-formats
        });

        Assert.Equal([(61, 47), (320, 240)], Poppler.ListImages(path).Select(image => (image.Width, image.Height)).Order());
    }

    [Fact]
    public void EachPageOfAScanIsAPage()
    {
        var scanPath = TestImages.FilePath("sampler-scan.tif");

        // skill begin: tiff-pages
        var scan = File.ReadAllBytes(scanPath);

        var contract = Document.Create(document =>
        {
            for (var number = 1; number <= TiffFile.PageCount(scan); number++)
            {
                document.Page(page => page.Content().Tiff(scan, number, ImageFit.Contain));
            }
        });
        // skill end: tiff-pages

        var path = GeneratedFiles.Save(contract.ToBytes());
        Qpdf.Check(path);
        Assert.Equal([1, 2, 3], Poppler.ListImages(path).Select(image => image.Page));
        Assert.Equal(3, Poppler.MediaBoxes(path).Count);
    }

    [Fact]
    public void AnImageHasThePixelsItsSizeNeeds()
    {
        var photo = TestImages.Bytes("landscape-444.jpg");

        // skill begin: downsample
        var catalogue = Document.Create(document =>
        {
            document.Settings(settings => settings.DownsampleImages(150));
            document.Page(page => page.Content().Width(72).Image(photo));
        });
        // skill end: downsample

        var path = GeneratedFiles.Save(catalogue.ToBytes());
        Qpdf.Check(path);
        var image = Assert.Single(Poppler.ListImages(path));
        Assert.Equal((150, 113), (image.Width, image.Height));
    }

    [Fact]
    public void TheCanvasDrawsAChart()
    {
        double[] values = [35, 60, 48, 90, 72];

        var path = SampleDocument.SaveContent(container =>
        {
            // skill begin: canvas
            container.Canvas(200, 100, canvas =>
            {
                for (var i = 0; i < values.Length; i++)
                {
                    canvas.Rectangle(10 + (i * 38), 95 - values[i], 28, values[i]).Fill(Color.FromHex("#3366AA"));
                }

                canvas.Line(0, 95, 200, 95).Stroke(Color.Black);
                canvas.Path(path => path.MoveTo(0, 20).LineTo(200, 20)).Stroke(Color.FromHex("#B00020"), 0.5).Dash(4, 2);
            });
            // skill end: canvas
        });

        var page = Poppler.RenderPage(path, 1, 72);
        Assert.Equal((0x33, 0x66, 0xAA), page.GetPixel(40 + 24, 40 + 80));
        Assert.Equal((0xFF, 0xFF, 0xFF), page.GetPixel(40 + 24, 40 + 50));
        Assert.Equal((0x33, 0x66, 0xAA), page.GetPixel(40 + 24 + (3 * 38), 40 + 50));
    }
}
