namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// Checks e-invoices with Mustang (spec E-09): the PDF, its Factur-X metadata, and the XML against its schema and business
/// rules. Its jar is the one <c>MAVIRAY_PDF_MUSTANG</c> names. It doesn't see everything: a metadata that names another
/// profile than the XML passes, and so does any relationship of the XML to the document. Of several invoices it reads the
/// last, whichever the metadata names.
/// </summary>
internal static class Mustang
{
    private const string JarVariable = "MAVIRAY_PDF_MUSTANG";

    /// <summary>Java and Mustang's jar, or skips or fails the test.</summary>
    public static (string Java, string Jar) Locate() => JavaTool.Locate(JarVariable, "Mustang");

    /// <summary>What Mustang says about the file.</summary>
    public static MustangReport Validate(string path)
    {
        var result = Run("--action", "validate", "--no-notices", "--disable-file-logging", "--source", path);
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

    /// <summary>
    /// The XML Mustang takes out of the file, which is the one it validates. Its exit code is 0 also when there is none, and
    /// it takes a file that isn't a PDF for the XML itself, so this says nothing without <see cref="Validate"/>.
    /// </summary>
    public static byte[] Extract(string path)
    {
        var directory = Directory.CreateTempSubdirectory("maviray-");
        try
        {
            var xml = Path.Combine(directory.FullName, "invoice.xml");
            var result = Run("--action", "extract", "--disable-file-logging", "--source", path, "--out", xml);
            Assert.True(File.Exists(xml), $"Mustang took no XML out of {path}: {result.StandardOutput}{result.StandardError}");
            return File.ReadAllBytes(xml);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>
    /// Fails the test unless Mustang accepts every part of the file, and the XML it read is <paramref name="xml"/>: with two
    /// of the same profile in a file, it may call one of them valid while the metadata speaks of the other.
    /// </summary>
    public static void Check(string path, byte[] xml)
    {
        Check(path, Validate(path));
        CheckXml(path, xml);
    }

    /// <summary>Fails the test unless the XML Mustang takes out of the file is <paramref name="xml"/>, byte for byte.</summary>
    public static void CheckXml(string path, byte[] xml)
    {
        var read = Extract(path);
        Assert.True(
            read.AsSpan().SequenceEqual(xml),
            $"Mustang reads another XML than the one given from {path}: {read.Length} bytes and not {xml.Length}. "
            + $"The first difference is at {read.AsSpan().CommonPrefixLength(xml)}.");
    }

    /// <summary>Fails the test unless Mustang accepted every part of the file.</summary>
    public static void Check(string path, MustangReport report) => Assert.True(
        report.Passes,
        $"Mustang doesn't accept {path}. Summaries: {string.Join(", ", report.Summaries)}. Errors: {string.Join(" | ", report.Errors)}");

    private static ToolResult Run(params string[] arguments)
    {
        var (java, jar) = Locate();
        return ExternalTool.RunFile(java, ["-Dfile.encoding=UTF-8", "-Dstdout.encoding=UTF-8", "-jar", jar, .. arguments]);
    }
}
