namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// Reading <c>pdftotext -bbox</c>'s output without the tool: an XHTML document with a DOCTYPE, whose <c>word</c>
/// elements carry each word's box in points from the page's top left.
/// </summary>
public sealed class PdftotextBboxParsingTests
{
    private const string Output =
        """
        <!DOCTYPE html PUBLIC "-//W3C//DTD XHTML 1.0 Transitional//EN" "http://www.w3.org/TR/xhtml1/DTD/xhtml1-transitional.dtd"><html xmlns="http://www.w3.org/1999/xhtml">
        <head>
        <title>Rechnung</title>
        </head>
        <body>
        <doc>
          <page width="595.275600" height="841.889800">
            <word xMin="56.692900" yMin="90.742900" xMax="90.495400" yMax="100.957900">Absender</word>
            <word xMin="100.000000" yMin="90.742900" xMax="110.500000" yMax="100.957900">A&amp;B</word>
          </page>
        </doc>
        </body>
        </html>
        """;

    [Fact]
    public void ReadsEachWordAndItsBox() =>
        Assert.Equal(
            [new PdfWord("Absender", 56.6929, 90.7429, 90.4954, 100.9579), new PdfWord("A&B", 100, 90.7429, 110.5, 100.9579)],
            Poppler.ReadWords(Output));
}
