using System.Text;
using Maviray.Pdf.Tests.Imaging;

namespace Maviray.Pdf.Tests.Validation;

// A page's content and its matrices (P3.23 plan, ruling 3), on a page of 200 by 200 with margins of 20: an image 30 by 20
// at the top left, placed by its own matrix, and under it a box moved 10 right and 20 down, whose matrix is the move. PDF's
// y axis points up, so the image's bottom is 200 - 20 - 20 = 160, and the move down is -20.
public sealed class PdfContentTests
{
    [Fact]
    public void TheMatricesAreReadFromTheDecodedContentInOrder()
    {
        var path = GeneratedFiles.Save(Document.Create(document =>
        {
            document.Settings(settings => settings.Deterministic().Conformance(PdfConformance.PdfA2b));
            document.Page(page =>
            {
                page.Size(200, 200).Margin(20);
                page.Content().Column(column =>
                {
                    column.Item().Width(30).Height(20).Image(TestImages.Bytes("rgb.jpg"), ImageFit.Stretch);
                    column.Item().Translate(10, 20).Width(10).Height(10).Background(Color.Black);
                });
            });
        }).ToBytes());

        Assert.DoesNotContain(" cm\n", Encoding.Latin1.GetString(File.ReadAllBytes(path)), StringComparison.Ordinal);
        Assert.Equal(
            [new PdfMatrix(30, 0, 0, 20, 20, 160, PaintsImage: true), new PdfMatrix(1, 0, 0, 1, 10, -20, PaintsImage: false)],
            PdfContent.Matrices(PdfContent.Page(path, 1)));
    }
}
