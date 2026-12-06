using System.Globalization;
using System.Runtime.CompilerServices;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Benchmarks.Tests;

// The MigraDoc scenarios (BM-01; P3.1 plan, Task 2): qpdf parses each, and the invoice and the catalogue have the pages
// their scenarios describe. The report's and the table's page counts are MigraDoc's own. qpdf checks their structure
// without decoding streams: PDFsharp 6.2.4 writes Flate streams that qpdf decodes with the warning "input stream is
// complete but output may still be valid", which is PDFsharp's, not this repository's.
public sealed class MigraDocScenarioTests
{
    [Fact]
    public void TheInvoiceIsOnePage()
    {
        var path = Save(MigraDocScenarios.Invoice());

        Qpdf.CheckStructure(path);
        Assert.Equal(1, Pages(path));
    }

    [Fact]
    public void TheReportPassesQpdf() => Qpdf.CheckStructure(Save(MigraDocScenarios.Report()));

    [Fact]
    public void TheTablePassesQpdf() => Qpdf.CheckStructure(Save(MigraDocScenarios.Table()));

    [Fact]
    public void TheCatalogueIsFiftyPages()
    {
        var path = Save(MigraDocScenarios.Catalogue());

        Qpdf.CheckStructure(path);
        Assert.Equal(50, Pages(path));
    }

    // The catalogue's PNGs go under the build output, the same files for every process, so runs don't pile them up in the
    // temporary folder (P3.1 review).
    [Fact]
    public void TheCatalogueWritesItsImagesUnderTheBuildOutput()
    {
        MigraDocScenarios.Catalogue();

        var temporary = Path.Combine(Path.GetTempPath(), "maviray-pdf-benchmarks", Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
        Assert.False(Directory.Exists(temporary), $"The catalogue wrote its images to {temporary}.");
        Assert.Equal(10, Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "generated-images"), "catalogue-*.png").Length);
    }

    // From 6.5.0, PDFsharp-MigraDoc is licensed AGPL-3.0-only, which this repository can't take (P3.1 plan, ruling 1).
    [Fact]
    public void PdfSharpStaysAtItsLastMitRelease()
    {
        var version = typeof(PdfSharp.Pdf.PdfDocument).Assembly.GetName().Version!;

        Assert.True(version.Major == 6 && version.Minor == 2, $"PDFsharp-MigraDoc is {version}. It stays at 6.2: from 6.5.0 it is licensed AGPL-3.0.");
    }

    private static int Pages(string path) =>
        int.Parse(ExternalTool.Run("qpdf", "--show-npages", path).StandardOutput.Trim(), CultureInfo.InvariantCulture);

    private static string Save(byte[] pdf, [CallerMemberName] string name = "")
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "generated", nameof(MigraDocScenarioTests));
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, name + ".pdf");
        File.WriteAllBytes(path, pdf);
        return path;
    }
}
