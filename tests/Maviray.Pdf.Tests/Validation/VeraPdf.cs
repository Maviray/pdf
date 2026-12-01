namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// Checks PDF/A files with veraPDF, the reference validator (spec E-09). Its jar is the one <c>MAVIRAY_PDF_VERAPDF</c>
/// names. It doesn't see everything: a character drawn as <c>.notdef</c> passes, because a subset gives the box a glyph
/// of its own, and nothing compares the XMP metadata with the Info dictionary in PDF/A-2 and PDF/A-3.
/// </summary>
internal static class VeraPdf
{
    private const string JarVariable = "MAVIRAY_PDF_VERAPDF";

    /// <summary>Java and veraPDF's jar, or skips or fails the test.</summary>
    public static (string Java, string Jar) Locate() => JavaTool.Locate(JarVariable, "veraPDF");

    /// <summary>What veraPDF says about the file as <paramref name="flavour"/>, <c>2b</c> or <c>3b</c>.</summary>
    public static VeraPdfReport Validate(string path, string flavour)
    {
        var (java, jar) = Locate();
        var result = ExternalTool.RunFile(
            java, "-cp", jar, "org.verapdf.apps.GreenfieldCliWrapper", "--flavour", flavour, "--format", "xml", path);
        try
        {
            return VeraPdfReport.Parse(result.StandardOutput);
        }
        catch (InvalidDataException error)
        {
            Assert.Fail($"veraPDF exited with {result.ExitCode} for {path}: {error.Message}");
            throw;
        }
    }

    /// <summary>Fails the test unless the file passes as <paramref name="flavour"/>, <c>2b</c> or <c>3b</c>.</summary>
    public static void Check(string path, string flavour)
    {
        var report = Validate(path, flavour);
        Assert.True(
            report.Passes(flavour),
            $"{path} isn't PDF/A-{flavour}. Profile: {report.Profile}, compliant: {report.Compliant}, passed checks: "
            + $"{report.PassedChecks}, failed rules: {string.Join(", ", report.FailedRules)}.");
    }
}
