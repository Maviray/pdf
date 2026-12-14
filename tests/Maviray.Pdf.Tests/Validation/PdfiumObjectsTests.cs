using Maviray.Pdf.Tests.Imaging;

namespace Maviray.Pdf.Tests.Validation;

// PDFium's page objects (P3.16 plan, ruling 4), on a page of 200 by 200 with margins of 20: an image 50 by 40 at the top
// left, and under it a box 30 by 20 whose border PDFium reads as four paths. PDF's y axis points up, so the image runs
// from 140 to 180 and the box from 120 to 140.
public sealed class PdfiumObjectsTests
{
    private const double Tolerance = 0.01;

    [Fact]
    public void TheImageAndTheBordersPathsHaveTheirBounds()
    {
        var path = GeneratedFiles.Save(Document.Create(document =>
        {
            document.Settings(settings => settings.Deterministic());
            document.Page(page =>
            {
                page.Size(200, 200).Margin(20);
                page.Content().Column(column =>
                {
                    column.Item().Width(50).Height(40).Image(TestImages.Bytes("rgb.jpg"), ImageFit.Stretch);
                    column.Item().Width(30).Height(20).Border(1, Color.Black);
                });
            });
        }).ToBytes());

        var objects = Pdfium.Objects(path, 1);

        Assert.Equal(["image", "path", "path", "path", "path"], objects.Select(item => item.Kind));
        AssertBounds((20, 140, 70, 180), objects[0]);
        var paths = objects.Skip(1).ToList();
        AssertBounds((20, 120, 50, 140), new PdfPageObject(
            "path", paths.Min(item => item.Left), paths.Min(item => item.Bottom), paths.Max(item => item.Right), paths.Max(item => item.Top)));
    }

    private static void AssertBounds((double Left, double Bottom, double Right, double Top) expected, PdfPageObject actual)
    {
        Assert.Equal(expected.Left, actual.Left, Tolerance);
        Assert.Equal(expected.Bottom, actual.Bottom, Tolerance);
        Assert.Equal(expected.Right, actual.Right, Tolerance);
        Assert.Equal(expected.Top, actual.Top, Tolerance);
    }
}
