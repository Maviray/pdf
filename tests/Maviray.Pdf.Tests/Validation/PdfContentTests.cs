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

    // A shadow blurred by 2, at half opacity, of a box 10 by 10 at the top left: its mask is (10 + 3 * 2) * 4 = 64 pixels
    // each way, drawn 16 by 16 from 1.5 * 2 = 3 left of the box and 3 above it, so from (17, 167), after the graphics
    // state that sets its opacity.
    [Fact]
    public void AMatrixAfterAGraphicsStateIsRead()
    {
        var path = GeneratedFiles.Save(Document.Create(document =>
        {
            document.Settings(settings => settings.Deterministic());
            document.Page(page =>
            {
                page.Size(200, 200).Margin(20);
                page.Content().Column(column =>
                    column.Item().Width(10).Height(10).Shadow(Color.Black, 2, opacity: 0.5).Background(Color.White));
            });
        }).ToBytes());

        var content = PdfContent.Page(path, 1);

        Assert.Matches(@"q\n/\S+ gs\n16 0 0 16 17 167 cm\n", content);
        Assert.Equal([new PdfMatrix(16, 0, 0, 16, 17, 167, PaintsImage: true)], PdfContent.Matrices(content));
    }

    // A cm after a clip, which the library doesn't write: the reader fails and names it, rather than skip a matrix that a
    // check would then miss.
    [Fact]
    public void AMatrixWrittenAnotherWayFails()
    {
        const string content = "q\n1 0 0 1 10 -20 cm\n0 0 10 10 re\nf\nQ\nq\n0 0 10 10 re\nW n\n2 0 0 2 5 5 cm\nQ\n";

        var failure = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => PdfContent.Matrices(content));

        Assert.Contains("2 0 0 2 5 5 cm", failure.Message, StringComparison.Ordinal);
    }
}
