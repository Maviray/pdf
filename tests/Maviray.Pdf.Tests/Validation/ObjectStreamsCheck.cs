using System.Globalization;
using System.Runtime.CompilerServices;

namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// Checks a gate file written with object streams against the same document written without them (spec RG-02, P4.1 plan,
/// ruling 12): qpdf passes it, every object that isn't a stream is in an object stream of at most 100 objects, veraPDF
/// passes it when it is PDF/A, and every page renders the same, pixel for pixel, and copies out the same text.
/// </summary>
internal static class ObjectStreamsCheck
{
    private const int MaxObjectsPerStream = 100;

    /// <summary>
    /// Saves <paramref name="withObjectStreams"/> as the calling test's generated file, checks it against the file at
    /// <paramref name="plainPath"/>, and returns its path.
    /// </summary>
    public static string Check(
        string plainPath,
        byte[] withObjectStreams,
        Renderer[] renderers,
        string? veraPdfFlavour = null,
        [CallerFilePath] string file = "",
        [CallerMemberName] string name = "")
    {
        ArgumentNullException.ThrowIfNull(renderers);
        var path = GeneratedFiles.Save(withObjectStreams, file, name);
        Qpdf.Check(path);
        CheckObjectStreams(path);
        if (veraPdfFlavour is not null)
        {
            VeraPdf.Check(path, veraPdfFlavour);
        }

        // The renders go next to copies in a short folder: next to the generated files, a render's path can pass Windows'
        // 260 characters, which pypdfium2 can't write (P4.1 log, ruling of Task 3).
        var folder = Directory.CreateTempSubdirectory("mpos-").FullName;
        try
        {
            var plainCopy = Path.Combine(folder, "plain.pdf");
            var packedCopy = Path.Combine(folder, "packed.pdf");
            File.Copy(plainPath, plainCopy);
            File.Copy(path, packedCopy);
            CompareCopies(plainCopy, packedCopy, renderers, $"{path} doesn't render as {plainPath} does");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }

        return path;
    }

    private static void CompareCopies(string plainPath, string path, Renderer[] renderers, string failure)
    {
        var pages = PageCount(path);
        Assert.Equal(PageCount(plainPath), pages);
        var failures = new List<string>();
        foreach (var renderer in renderers)
        {
            for (var page = 1; page <= pages; page++)
            {
                var plain = Render(renderer, plainPath, page);
                var packed = Render(renderer, path, page);
                if (!packed.IsSameAs(plain))
                {
                    failures.Add($"page {page}, {renderer}");
                }
            }
        }

        if (failures.Count > 0)
        {
            Assert.Fail($"{failure}: {string.Join("; ", failures)}.");
        }

        Assert.Equal(Poppler.ExtractText(plainPath), Poppler.ExtractText(path));
        for (var page = 1; page <= pages; page++)
        {
            Assert.Equal(Pdfium.Text(plainPath, page), Pdfium.Text(path, page));
        }
    }

    // Every object qpdf finds at the top level is a stream, and every other one is in an object stream of at most 100
    // (RG-02).
    private static void CheckObjectStreams(string path)
    {
        var streams = Qpdf.StreamObjects(path);
        var counts = new Dictionary<int, int>();
        foreach (var (number, (offset, stream)) in Qpdf.CrossReference(path))
        {
            if (offset is not null)
            {
                Assert.True(streams.Contains(number), $"Object {number} of {path} isn't a stream, and isn't in an object stream.");
            }
            else
            {
                counts[stream!.Value] = counts.GetValueOrDefault(stream.Value) + 1;
            }
        }

        Assert.True(counts.Count > 0, $"{path} has no object stream.");
        foreach (var (stream, count) in counts)
        {
            Assert.True(count <= MaxObjectsPerStream, $"Object stream {stream} of {path} holds {count} objects.");
            Assert.Equal("/ObjStm", Qpdf.Stream(path, stream).Dictionary.GetProperty("/Type").GetString());
        }
    }

    private static PpmImage Render(Renderer renderer, string path, int page) => renderer == Renderer.Poppler
        ? Poppler.RenderPage(path, page, Renders.Resolution)
        : Pdfium.RenderPage(path, page, Renders.Resolution);

    private static int PageCount(string path) => int.Parse(Poppler.Info(path)["Pages"], CultureInfo.InvariantCulture);
}
