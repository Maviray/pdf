using System.Globalization;
using System.Text.RegularExpressions;

namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// Compares every page of a gate document with its approved renders (spec VR-01 to VR-04; P2.22 plan, ruling 4). The
/// approved renders are <c>Renders/&lt;renderer&gt;/&lt;document&gt;-&lt;page&gt;.png</c> in the test project, made under the
/// setup in <c>Renders/setup.json</c>. They are compared only under that setup. Under another, nothing is compared: in CI,
/// where <c>CI</c> is <c>true</c>, the test fails, and elsewhere it warns. A page that doesn't match leaves its render, and
/// an image of the differences, in <c>generated/Renders/&lt;renderer&gt;/</c>, which CI uploads.
/// </summary>
internal static class Renders
{
    /// <summary>
    /// The resolution every page is rendered at, two pixels to the point. At 72 dpi both renderers snap a thin fill's
    /// edges to whole pixels, and poppler a line's baseline, so a change of half a point can draw no difference (P2.22 log).
    /// </summary>
    public const int Resolution = 144;

    /// <summary>Compares every page of the PDF at <paramref name="path"/>, named <paramref name="document"/>, as each renderer draws it.</summary>
    public static void Check(string path, string document, params Renderer[] renderers) =>
        Check(
            path,
            document,
            renderers,
            Path.Combine(AppContext.BaseDirectory, "Renders"),
            Path.Combine(AppContext.BaseDirectory, "generated", "Renders"),
            RenderSetup.Read(Path.Combine(AppContext.BaseDirectory, "Renders", "setup.json")),
            RenderSetup.Current,
            string.Equals(Environment.GetEnvironmentVariable("CI"), "true", StringComparison.OrdinalIgnoreCase),
            TestContext.Current.AddWarning);

    /// <summary>
    /// As the public overload, with the folders and setups given. Under a setup other than <paramref name="approved"/>,
    /// it fails when <paramref name="failOnOtherSetup"/> is set, and otherwise passes its message to <paramref name="warn"/>.
    /// </summary>
    internal static void Check(
        string path,
        string document,
        IReadOnlyList<Renderer> renderers,
        string approvedFolder,
        string generatedFolder,
        RenderSetup approved,
        RenderSetup current,
        bool failOnOtherSetup,
        Action<string> warn)
    {
        var differences = RenderSetup.Differences(approved, current);
        if (differences.Count > 0)
        {
            var message = $"The renders of {document} weren't compared, because this setup isn't the approved one: {string.Join("; ", differences)}.";
            if (failOnOtherSetup)
            {
                Assert.Fail(message);
            }

            warn(message);
            return;
        }

        var pages = int.Parse(Poppler.Info(path)["Pages"], CultureInfo.InvariantCulture);
        var failures = new List<string>();
        foreach (var renderer in renderers)
        {
            var name = Name(renderer);
            var approvedPages = ApprovedPages(Path.Combine(approvedFolder, name), document);
            if (approvedPages > 0 && approvedPages != pages)
            {
                failures.Add($"{document} has {pages} page{(pages == 1 ? "" : "s")}, and {name} has approved renders of {approvedPages}");
            }

            for (var page = 1; page <= pages; page++)
            {
                if (Compare(path, document, renderer, page, approvedFolder, generatedFolder) is { } failure)
                {
                    failures.Add($"{document}, page {page}, {name}: {failure}");
                }
            }
        }

        if (failures.Count > 0)
        {
            Assert.Fail(
                $"The renders of {document} don't match the approved ones. The new renders are in {generatedFolder}, and docs/qa/guides/rendering-checks.md says how to approve them.\n"
                + string.Join('\n', failures));
        }
    }

    /// <summary>What is wrong with the page's render, or <see langword="null"/> when it matches its approved render.</summary>
    private static string? Compare(string path, string document, Renderer renderer, int page, string approvedFolder, string generatedFolder)
    {
        var name = Name(renderer);
        var render = renderer == Renderer.Poppler ? Poppler.RenderPage(path, page, Resolution) : Pdfium.RenderPage(path, page, Resolution);
        var file = $"{document}-{page.ToString(CultureInfo.InvariantCulture)}";
        var approvedPath = Path.Combine(approvedFolder, name, file + ".png");
        var folder = Path.Combine(generatedFolder, name);
        if (!File.Exists(approvedPath))
        {
            Leave(render, null, folder, file);
            return "no approved render";
        }

        Directory.CreateDirectory(folder);
        var decoded = Path.Combine(folder, file + "-approved.ppm");
        var approvedRender = Pillow.TryRead(approvedPath, decoded, out var error);
        File.Delete(decoded);
        if (approvedRender is null)
        {
            Leave(render, null, folder, file);
            return $"the approved render {approvedPath} can't be read: {error}";
        }

        var difference = RenderComparison.Compare(approvedRender, render);
        if (difference.Matches)
        {
            return null;
        }

        Leave(render, approvedRender, folder, file);
        if (!difference.SameSize)
        {
            return $"the render is {render.Width} × {render.Height} pixels, and the approved one {approvedRender.Width} × {approvedRender.Height}";
        }

        var box = difference.Box!.Value;
        return $"{difference.Pixels} pixels differ, in the box at ({box.X}, {box.Y}), {box.Width} × {box.Height} pixels";
    }

    /// <summary>Writes the render as a PNG and, when the approved render has its size, the image of the differences.</summary>
    private static void Leave(PpmImage render, PpmImage? approved, string folder, string file)
    {
        Directory.CreateDirectory(folder);
        var ppm = Path.Combine(folder, file + ".ppm");
        File.WriteAllBytes(ppm, render.ToBytes());
        Pillow.WritePng(ppm, Path.Combine(folder, file + ".png"));
        File.Delete(ppm);
        if (approved is not null && approved.Width == render.Width && approved.Height == render.Height)
        {
            File.WriteAllBytes(Path.Combine(folder, file + "-diff.ppm"), Differences(approved, render));
        }
    }

    /// <summary>A binary PPM with each pixel that differs in red, and the others in the new render's grey, faded.</summary>
    private static byte[] Differences(PpmImage approved, PpmImage render)
    {
        var header = System.Text.Encoding.ASCII.GetBytes($"P6\n{render.Width} {render.Height}\n255\n");
        var bytes = new byte[header.Length + (render.Width * render.Height * 3)];
        header.CopyTo(bytes, 0);
        var index = header.Length;
        for (var y = 0; y < render.Height; y++)
        {
            for (var x = 0; x < render.Width; x++)
            {
                var pixel = render.GetPixel(x, y);
                if (RenderComparison.Differs(approved.GetPixel(x, y), pixel))
                {
                    (bytes[index], bytes[index + 1], bytes[index + 2]) = (255, 0, 0);
                }
                else
                {
                    var grey = (byte)(96 + (((pixel.R * 299) + (pixel.G * 587) + (pixel.B * 114)) / 2000));
                    (bytes[index], bytes[index + 1], bytes[index + 2]) = (grey, grey, grey);
                }

                index += 3;
            }
        }

        return bytes;
    }

    /// <summary>The number of approved renders of the document, <c>&lt;document&gt;-&lt;page&gt;.png</c>, in the folder.</summary>
    private static int ApprovedPages(string folder, string document) =>
        Directory.Exists(folder)
            ? Directory.GetFiles(folder, document + "-*.png").Count(file => Regex.IsMatch(Path.GetFileName(file), $"^{Regex.Escape(document)}-[0-9]+\\.png$"))
            : 0;

    private static string Name(Renderer renderer) => renderer switch
    {
        Renderer.Poppler => "poppler",
        Renderer.Pdfium => "pdfium",
        _ => throw new ArgumentOutOfRangeException(nameof(renderer)),
    };
}
