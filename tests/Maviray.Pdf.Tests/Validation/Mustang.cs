namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// Checks e-invoices with Mustang (spec E-09): the PDF, its Factur-X metadata, and the XML against its schema and business
/// rules. Its jar is the one <c>MAVIRAY_PDF_MUSTANG</c> names. It doesn't see everything: a metadata that names another
/// profile than the XML passes, and so does any relationship of the XML to the document.
/// </summary>
internal static class Mustang
{
    private const string JarVariable = "MAVIRAY_PDF_MUSTANG";

    /// <summary>Java and Mustang's jar, or skips or fails the test.</summary>
    public static (string Java, string Jar) Locate() => JavaTool.Locate(JarVariable, "Mustang");

    /// <summary>What Mustang says about the file.</summary>
    public static MustangReport Validate(string path)
    {
        var (java, jar) = Locate();
        var result = ExternalTool.RunFile(
            java, "-Dfile.encoding=UTF-8", "-Dstdout.encoding=UTF-8", "-jar", jar,
            "--action", "validate", "--no-notices", "--disable-file-logging", "--source", path);
        try
        {
            return MustangReport.Parse(result.StandardOutput);
        }
        catch (InvalidDataException error)
        {
            Assert.Fail($"Mustang exited with {result.ExitCode} for {path}: {error.Message}\n{result.StandardError}");
            throw;
        }
    }

    /// <summary>Fails the test unless Mustang accepts every part of the file.</summary>
    public static void Check(string path) => Check(path, Validate(path));

    /// <summary>As <see cref="Check(string)"/>, with the report it already wrote.</summary>
    public static void Check(string path, MustangReport report) => Assert.True(
        report.Passes,
        $"Mustang doesn't accept {path}. Summaries: {string.Join(", ", report.Summaries)}. Errors: {string.Join(" | ", report.Errors)}");
}
