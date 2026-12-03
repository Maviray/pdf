namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// Reads images with Pillow, through <c>pillow_check.py</c>, as an independent decoder (spec IM-11). Python counts as
/// installed only when <c>import PIL</c> succeeds. A missing Pillow skips the check, or fails it when
/// <c>MAVIRAY_PDF_REQUIRE_VALIDATORS</c> is <c>true</c>.
/// </summary>
internal static class Pillow
{
    private const string Missing =
        "Pillow is not installed. Install it with 'pip install pillow' or the python3-pil package to run this check.";

    private static readonly Lazy<string?> Interpreter = new(FindPython);

    /// <summary>
    /// The image at <paramref name="imagePath"/> as Pillow reads it, turned by its Exif orientation, as RGB. With
    /// <paramref name="inverted"/>, a CMYK image's values are inverted first. The test fails if Pillow can't read it.
    /// </summary>
    public static PpmImage Read(string imagePath, bool inverted = false)
    {
        var python = Interpreter.Value;
        if (python is null)
        {
            ExternalTool.Unavailable(Missing);
            throw new InvalidOperationException(Missing);
        }

        var folder = Path.Combine(AppContext.BaseDirectory, "generated", "Pillow");
        Directory.CreateDirectory(folder);
        var output = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(imagePath)}{(inverted ? "-inverted" : "")}.ppm");
        var script = Path.Combine(AppContext.BaseDirectory, "Validation", "pillow_check.py");
        string[] arguments = inverted ? ["-I", script, "ppm", imagePath, output, "--inverted"] : ["-I", script, "ppm", imagePath, output];
        var result = ExternalTool.RunFile(python, arguments);
        if (result.ExitCode != 0)
        {
            Assert.Fail($"Pillow couldn't read {imagePath} (exit code {result.ExitCode}):\n{result.StandardError}");
        }

        return PpmImage.Parse(File.ReadAllBytes(output));
    }

    private static string? FindPython()
    {
        foreach (var name in new[] { "python3", "python" })
        {
            if (ExternalTool.Find(name) is { } path && ExternalTool.RunFile(path, "-I", "-c", "import PIL").ExitCode == 0)
            {
                return path;
            }
        }

        return null;
    }
}
