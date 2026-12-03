namespace Maviray.Pdf.Tests.Fuzz;

/// <summary>
/// The fuzz corpus (spec IM-09): a folder per target under <c>Fuzz/Corpus</c>, with the seeds and every finding. It is
/// read from the source tree, as the test images are (P2.13 plan, ruling 7), and CI's fuzz workflow starts from it.
/// </summary>
internal static class FuzzCorpus
{
    private const string Root = "tests/Maviray.Pdf.Tests/Fuzz/Corpus";

    /// <summary>The folder of <paramref name="target"/>'s files, found in a parent of the test output.</summary>
    public static string Folder(string target)
    {
        var relative = Path.Combine(Root, target);
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "tests", "Maviray.Pdf.Tests")))
            {
                return Path.Combine(directory.FullName, relative);
            }
        }

        throw new DirectoryNotFoundException($"No parent of {AppContext.BaseDirectory} holds tests/Maviray.Pdf.Tests.");
    }

    /// <summary><paramref name="target"/>'s files, by name, or none if its folder doesn't exist yet.</summary>
    public static IReadOnlyList<string> Files(string target)
    {
        var folder = Folder(target);
        return Directory.Exists(folder) ? [.. Directory.GetFiles(folder).OrderBy(file => file, StringComparer.Ordinal)] : [];
    }
}
