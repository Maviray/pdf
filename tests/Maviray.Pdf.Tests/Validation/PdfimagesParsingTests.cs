namespace Maviray.Pdf.Tests.Validation;

public sealed class PdfimagesParsingTests
{
    // Recorded from poppler 26.09's pdfimages -list, with Windows line ends.
    private const string Listing =
        "page   num  type   width height color comp bpc  enc interp  object ID x-ppi y-ppi size ratio\r\n" +
        "--------------------------------------------------------------------------------------------\r\n" +
        "   1     0 image      48    32  gray    1   8  jpeg   no         2  0    72    72  363B  24%\r\n" +
        "   1     1 image      32    48  rgb     3   8  jpeg   no         5  0    72    72  741B  16%\r\n" +
        "   3     2 smask      48    32  gray    1   8  image  no        14  0    72    72  100B 9.0%\r\n";

    [Fact]
    public void ItReadsTheListing() => Assert.Equal(
        [
            new PdfImageReport(1, "image", 48, 32, "gray", 1, 8, "jpeg", 2, 72, 72),
            new PdfImageReport(1, "image", 32, 48, "rgb", 3, 8, "jpeg", 5, 72, 72),
            new PdfImageReport(3, "smask", 48, 32, "gray", 1, 8, "image", 14, 72, 72),
        ],
        Poppler.ReadImages(Listing));
}
