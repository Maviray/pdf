using System.Globalization;
using System.Text;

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
        var output = Output(imagePath, inverted ? "-inverted" : "");
        string[] arguments = inverted ? ["-I", Script, "ppm", imagePath, output, "--inverted"] : ["-I", Script, "ppm", imagePath, output];
        var result = ExternalTool.RunFile(python, arguments);
        if (result.ExitCode != 0)
        {
            Assert.Fail($"Pillow couldn't read {imagePath} (exit code {result.ExitCode}):\n{result.StandardError}");
        }

        return PpmImage.Parse(File.ReadAllBytes(output));
    }

    /// <summary>
    /// The image at <paramref name="imagePath"/> as Pillow reads it, turned by its Exif orientation, and converted to
    /// sRGB through the ICC profile its file carries, by LittleCMS at relative colorimetric: the intent a PDF without
    /// <c>/Intent</c> implies (spec IC-03). A palette image is read through its profile too. An image without a profile is
    /// read as <see cref="Read"/> reads it. The test fails if Pillow can't read it (P4.4 plan, ruling 5).
    /// </summary>
    public static PpmImage ReadInSrgb(string imagePath)
    {
        var python = Python();
        var output = Output(imagePath, "-srgb");
        var result = ExternalTool.RunFile(python, "-I", Script, "srgb", imagePath, output);
        if (result.ExitCode != 0)
        {
            Assert.Fail($"Pillow couldn't read {imagePath} in sRGB (exit code {result.ExitCode}):\n{result.StandardError}");
        }

        return PpmImage.Parse(File.ReadAllBytes(output));
    }

    /// <summary>
    /// The JPEG at <paramref name="imagePath"/> as Pillow decodes it: its samples as the file stores them, neither turned
    /// nor converted, save that three components are RGB (P4.6 plan, ruling 13). The test fails if Pillow can't read it.
    /// </summary>
    public static RawImage ReadRaw(string imagePath) => Raw("raw", imagePath);

    /// <summary>
    /// The first frame of the image at <paramref name="imagePath"/> as Pillow decodes it: as RGBA, neither turned nor
    /// converted by its profile, with an alpha of 255 where the image has none (P4.10 plan, Task 2). The test fails if
    /// Pillow can't read it.
    /// </summary>
    public static RawImage ReadRgba(string imagePath) => Raw("rgba", imagePath);

    /// <summary>
    /// A page of the TIFF at <paramref name="imagePath"/>, counted from 1, as Pillow decodes it: neither turned nor converted by
    /// its profile, a palette as its colours, and a grey of 16 bits as <c>L;16</c> (P4.13 plan, Task 4). The test fails if
    /// Pillow can't read it.
    /// </summary>
    public static RawImage ReadPage(string imagePath, int page) => Raw("page", imagePath, page);

    /// <summary>
    /// A page of the image at <paramref name="imagePath"/>, counted from 1, scaled down to <paramref name="width"/> by
    /// <paramref name="height"/> pixels by an exact area average, which the script works out in whole numbers (P4 image
    /// downsampling spec, RG-02): as stored, a palette as its colours, and a colour weighted by its alpha. The test fails if
    /// the script can't.
    /// </summary>
    public static RawImage AreaAverage(string imagePath, int width, int height, int page = 1) =>
        Raw("area", imagePath, page, width, height);

    /// <summary>
    /// The image at <paramref name="imagePath"/>, which has no transparency, scaled down by whole factors by Pillow's own
    /// <c>reduce</c>, to check <see cref="AreaAverage"/> with. The test fails if the script can't.
    /// </summary>
    public static RawImage Reduce(string imagePath, int across, int down) =>
        Raw("reduce", imagePath, across, down);

    /// <summary>
    /// What a PDF must hold of a page of the image at <paramref name="imagePath"/>, counted from 1, when it is stored without
    /// loss: as Pillow decodes it, or as the script works it out where Pillow cuts off what the spec rounds (P4 image formats
    /// spec, RG-02). The test fails if the script can't.
    /// </summary>
    public static RawImage Samples(string imagePath, int page = 1) => Raw("samples", imagePath, page);

    private static RawImage Raw(string mode, string imagePath, params int[] sizes)
    {
        // Out of the generated folder, which CI uploads: the benchmarks' images take 3 MB each.
        var output = Path.Combine(Path.GetTempPath(), $"maviray-pdf-raw-{Guid.NewGuid():N}");
        try
        {
            var result = ExternalTool.RunFile(
                Python(), ["-I", Script, mode, imagePath, .. sizes.Select(size => size.ToString(CultureInfo.InvariantCulture)), output]);
            if (result.ExitCode != 0)
            {
                Assert.Fail($"Pillow couldn't read {imagePath} {mode} (exit code {result.ExitCode}):\n{result.StandardError}");
            }

            var bytes = File.ReadAllBytes(output);
            var end = Array.IndexOf(bytes, (byte)'\n');
            var header = Encoding.ASCII.GetString(bytes, 0, end).Split(' ');
            return new RawImage(header[0], int.Parse(header[1], CultureInfo.InvariantCulture), int.Parse(header[2], CultureInfo.InvariantCulture), bytes[(end + 1)..]);
        }
        finally
        {
            File.Delete(output);
        }
    }

    /// <summary>
    /// Writes <paramref name="image"/>, as <see cref="ReadRaw"/> gives one, to <paramref name="jpegPath"/> with Pillow's own
    /// encoder: at <paramref name="quality"/>, 1 to 100, with the chroma of <paramref name="subsampling"/>, <c>4:4:4</c>,
    /// <c>4:2:2</c> or <c>4:2:0</c>, and Huffman tables made for the image. The test fails if Pillow can't (P4.7 plan, Task 4).
    /// </summary>
    public static void WriteJpeg(RawImage image, string jpegPath, int quality, string subsampling) =>
        Write("jpeg", image, jpegPath, quality.ToString(CultureInfo.InvariantCulture), subsampling);

    private static void Write(string mode, RawImage image, string path, params string[] arguments)
    {
        var raw = Path.Combine(Path.GetTempPath(), $"maviray-pdf-raw-{Guid.NewGuid():N}");
        try
        {
            var header = string.Create(CultureInfo.InvariantCulture, $"{image.Mode} {image.Width} {image.Height}\n");
            File.WriteAllBytes(raw, [.. Encoding.ASCII.GetBytes(header), .. image.Samples]);
            var result = ExternalTool.RunFile(Python(), ["-I", Script, mode, raw, path, .. arguments]);
            if (result.ExitCode != 0)
            {
                Assert.Fail($"Pillow couldn't write {path} (exit code {result.ExitCode}):\n{result.StandardError}");
            }
        }
        finally
        {
            File.Delete(raw);
        }
    }

    /// <summary>
    /// Writes <paramref name="image"/>, whose samples are 0 for black and 255 for white, to <paramref name="tiffPath"/> as a page
    /// of 1 bit with the fax data of Pillow's libtiff. The test fails if Pillow can't (P4.14 plan, Task 1).
    /// </summary>
    /// <param name="image">The image, in the mode <c>L</c>.</param>
    /// <param name="tiffPath">Where the file goes.</param>
    /// <param name="compression">2, 3 or 4.</param>
    /// <param name="options">Its <c>T4Options</c>, for compression 3.</param>
    /// <param name="rows">The rows of a strip.</param>
    public static void WriteTiff(RawImage image, string tiffPath, int compression, int options, int rows)
    {
        string Text(int value) => value.ToString(CultureInfo.InvariantCulture);
        Write("tiff", image, tiffPath, Text(compression), Text(options), Text(rows));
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

    /// <summary>Where Pillow's reading of <paramref name="imagePath"/> is written: <c>generated/Pillow/&lt;stem&gt;&lt;suffix&gt;.ppm</c>.</summary>
    private static string Output(string imagePath, string suffix)
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "generated", "Pillow");
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(imagePath)}{suffix}.ppm");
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
