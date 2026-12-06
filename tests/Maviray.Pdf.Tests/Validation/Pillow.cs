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

    private static string Script => Path.Combine(AppContext.BaseDirectory, "Validation", "pillow_check.py");

    /// <summary>
    /// The image at <paramref name="imagePath"/> as Pillow reads it, turned by its Exif orientation, as RGB. With
    /// <paramref name="inverted"/>, a CMYK image's values are inverted first. The test fails if Pillow can't read it.
    /// </summary>
    public static PpmImage Read(string imagePath, bool inverted = false)
    {
        var python = Python();
        var folder = Path.Combine(AppContext.BaseDirectory, "generated", "Pillow");
        Directory.CreateDirectory(folder);
        var output = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(imagePath)}{(inverted ? "-inverted" : "")}.ppm");
        string[] arguments = inverted ? ["-I", Script, "ppm", imagePath, output, "--inverted"] : ["-I", Script, "ppm", imagePath, output];
        var result = ExternalTool.RunFile(python, arguments);
        if (result.ExitCode != 0)
        {
            Assert.Fail($"Pillow couldn't read {imagePath} (exit code {result.ExitCode}):\n{result.StandardError}");
        }

        return PpmImage.Parse(File.ReadAllBytes(output));
    }

    /// <summary>
    /// The image at <paramref name="imagePath"/> as RGB, written to <paramref name="ppmPath"/> on the way, or
    /// <see langword="null"/> with Pillow's <paramref name="error"/> when Pillow can't read it.
    /// </summary>
    public static PpmImage? TryRead(string imagePath, string ppmPath, out string error)
    {
        var result = ExternalTool.RunFile(Python(), "-I", Script, "ppm", imagePath, ppmPath);
        error = result.StandardError.Trim();
        return result.ExitCode == 0 ? PpmImage.Parse(File.ReadAllBytes(ppmPath)) : null;
    }

    /// <summary>Writes the image at <paramref name="imagePath"/> as a PNG to <paramref name="pngPath"/>. The test fails if Pillow can't.</summary>
    public static void WritePng(string imagePath, string pngPath)
    {
        var result = ExternalTool.RunFile(Python(), "-I", Script, "png", imagePath, pngPath);
        if (result.ExitCode != 0)
        {
            Assert.Fail($"Pillow couldn't write {imagePath} as a PNG (exit code {result.ExitCode}):\n{result.StandardError}");
        }
    }

    private static string Python()
    {
        if (Interpreter.Value is { } python)
        {
            return python;
        }

        ExternalTool.Unavailable(Missing);
        throw new InvalidOperationException(Missing);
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
