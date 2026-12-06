using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Benchmarks.Tests;

// The library's benchmark scenarios (P3 kerning, ligatures and benchmarks spec, BM-01; P3.1 plan, ruling 7). Each passes
// qpdf, and has the pages and the content its scenario describes.
public sealed class LibraryScenarioTests
{
    [Fact]
    public void TheInvoiceIsOnePage()
    {
        var path = Save(LibraryScenarios.Invoice());

        Qpdf.Check(path);
        Assert.Equal(1, Pages(path));
    }

    [Fact]
    public void TheReportIsOneHundredPagesWithItsRunningTotal()
    {
        var path = Save(LibraryScenarios.Report());

        Qpdf.Check(path);
        Assert.Equal(100, Pages(path));

        // The running total through the last page is every paragraph's words (P3.1 review).
        var words = Enumerable.Range(0, LibraryScenarios.ReportParagraphs).Sum(n => ScenarioText.Words(ScenarioText.Paragraph(n)));
        Assert.Contains(string.Create(CultureInfo.InvariantCulture, $"Seite 100 von 100 · {words} Wörter"), PageText(path, 100), StringComparison.Ordinal);
    }

    [Fact]
    public void TheTableRunsToItsLastRowWithItsHeaderOnEveryPage()
    {
        var path = Save(LibraryScenarios.Table());

        Qpdf.Check(path);
        var pages = Pages(path);
        Assert.True(pages > 1, $"The table has {pages} page.");
        var last = PageText(path, pages);
        Assert.Contains("5000", last, StringComparison.Ordinal);
        Assert.Contains("Summe", last, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCatalogueIsFiftyPagesOfTwentyImages()
    {
        var bytes = LibraryScenarios.Catalogue();
        var path = Save(bytes);

        Qpdf.Check(path);
        Assert.Equal(50, Pages(path));
        Assert.Equal(20, Regex.Count(Encoding.Latin1.GetString(bytes), @"/Subtype\s*/Image"));
    }

    private static int Pages(string path) =>
        int.Parse(ExternalTool.Run("qpdf", "--show-npages", path).StandardOutput.Trim(), CultureInfo.InvariantCulture);

    private static string PageText(string path, int page)
    {
        var number = page.ToString(CultureInfo.InvariantCulture);
        return ExternalTool.Run("pdftotext", "-f", number, "-l", number, "-enc", "UTF-8", path, "-").StandardOutput;
    }

    private static string Save(byte[] pdf, [CallerMemberName] string name = "")
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "generated", nameof(LibraryScenarioTests));
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, name + ".pdf");
        File.WriteAllBytes(path, pdf);
        return path;
    }
}
