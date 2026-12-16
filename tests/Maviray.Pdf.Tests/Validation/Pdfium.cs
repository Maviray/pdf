using System.Globalization;

namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// Renders pages with PDFium, and reads their text, through pypdfium2 and <c>pdfium_render.py</c> (spec VR-02). Python
/// counts as installed only when <c>import pypdfium2</c> succeeds. A missing pypdfium2 skips the check, or fails it when
/// <c>MAVIRAY_PDF_REQUIRE_VALIDATORS</c> is <c>true</c>.
/// </summary>
internal static class Pdfium
{
    private const string Missing =
        "pypdfium2 is not installed. Install it with 'pip install pypdfium2==5.15.2' to run this check.";

    private static readonly Lazy<string?> Interpreter = new(FindPython);

    private static string Script => Path.Combine(AppContext.BaseDirectory, "Validation", "pdfium_render.py");

    /// <summary>
    /// Page <paramref name="page"/>, counted from 1, of the PDF at <paramref name="path"/>, rendered at
    /// <paramref name="resolution"/> dots per inch. The render is kept next to the PDF. The test fails if PDFium can't
    /// render it.
    /// </summary>
    public static PpmImage RenderPage(string path, int page, int resolution)
    {
        var python = Python();
        var directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        var output = Path.Combine(directory, $"{Path.GetFileNameWithoutExtension(path)}@pdfium-{resolution}dpi-p{page}.ppm");
        var result = ExternalTool.RunFile(python, "-I", Script, "render", path, page.ToString(CultureInfo.InvariantCulture), resolution.ToString(CultureInfo.InvariantCulture), output);
        if (result.ExitCode != 0)
        {
            Assert.Fail($"PDFium couldn't render page {page} of {path} (exit code {result.ExitCode}):\n{result.StandardError}");
        }

        return PpmImage.Parse(File.ReadAllBytes(output));
    }

    /// <summary>
    /// The text of page <paramref name="page"/>, counted from 1, of the PDF at <paramref name="path"/>, as PDFium reads it:
    /// what Chrome's viewer copies, with the spaces PDFium generates where it sees a gap. The test fails if PDFium can't
    /// read it.
    /// </summary>
    public static string Text(string path, int page)
    {
        var result = ExternalTool.RunFile(Python(), "-I", Script, "text", path, page.ToString(CultureInfo.InvariantCulture));
        if (result.ExitCode != 0)
        {
            Assert.Fail($"PDFium couldn't read the text of page {page} of {path} (exit code {result.ExitCode}):\n{result.StandardError}");
        }

        return result.StandardOutput;
    }

    /// <summary>
    /// Each page's label, as PDFium reads it from the file's page labels: what Chrome's viewer shows in its page box (spec
    /// PN-03). A page without a label reads as empty. The test fails if PDFium can't read the file.
    /// </summary>
    public static IReadOnlyList<string> PageLabels(string path)
    {
        var result = ExternalTool.RunFile(Python(), "-I", Script, "labels", path);
        if (result.ExitCode != 0)
        {
            Assert.Fail($"PDFium couldn't read the page labels of {path} (exit code {result.ExitCode}):\n{result.StandardError}");
        }

        // Each label ends with a line break, so the last piece is empty.
        return result.StandardOutput.Split('\n')[..^1];
    }

    /// <summary>
    /// The image, path and text objects of page <paramref name="page"/>, counted from 1, of the PDF at
    /// <paramref name="path"/>, in content order, with their bounds as PDFium reads them, and a path's fill colour and
    /// alpha. Those inside a form XObject are listed too, after the form, as pypdfium2 finds them. The test fails if
    /// PDFium can't read the page.
    /// </summary>
    public static IReadOnlyList<PdfPageObject> Objects(string path, int page)
    {
        var result = ExternalTool.RunFile(Python(), "-I", Script, "objects", path, page.ToString(CultureInfo.InvariantCulture));
        if (result.ExitCode != 0)
        {
            Assert.Fail($"PDFium couldn't read the objects of page {page} of {path} (exit code {result.ExitCode}):\n{result.StandardError}");
        }

        return result.StandardOutput
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Split(' '))
            .Select(columns => new PdfPageObject(
                columns[0],
                double.Parse(columns[1], CultureInfo.InvariantCulture),
                double.Parse(columns[2], CultureInfo.InvariantCulture),
                double.Parse(columns[3], CultureInfo.InvariantCulture),
                double.Parse(columns[4], CultureInfo.InvariantCulture),
                columns.Length > 5 ? columns[5] : "",
                columns.Length > 6 ? int.Parse(columns[6], CultureInfo.InvariantCulture) : 0))
            .ToList();
    }

    /// <summary>pypdfium2's version and PDFium's, as they report them, or empty when pypdfium2 isn't installed.</summary>
    public static (string Pypdfium2, string Pdfium) Versions()
    {
        if (Interpreter.Value is not { } python)
        {
            return ("", "");
        }

        var result = ExternalTool.RunFile(python, "-I", Script, "version");
        if (result.ExitCode != 0)
        {
            Assert.Fail($"pdfium_render.py version exited with {result.ExitCode}:\n{result.StandardError}");
        }

        var lines = result.StandardOutput.Split('\n', StringSplitOptions.TrimEntries);
        string Version(string name) => lines.FirstOrDefault(line => line.StartsWith(name + " ", StringComparison.Ordinal))?[(name.Length + 1)..] ?? "";
        return (Version("pypdfium2"), Version("pdfium"));
    }

    private static string Python()
    {
        if (Interpreter.Value is { } path)
        {
            return path;
        }

        ExternalTool.Unavailable(Missing);
        throw new InvalidOperationException(Missing);
    }

    private static string? FindPython()
    {
        foreach (var name in new[] { "python3", "python" })
        {
            if (ExternalTool.Find(name) is { } path && ExternalTool.RunFile(path, "-I", "-c", "import pypdfium2").ExitCode == 0)
            {
                return path;
            }
        }

        return null;
    }
}
