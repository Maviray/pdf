using System.Diagnostics;
using System.Globalization;
using System.Text;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.FontsSystem;

// The machine's own font folders (SF-02 to SF-04). Installed fonts differ from machine to machine, so these tests
// check only that the folders give a family that registers, and on Windows the families every installation has. They
// run where the suite runs: on CI's Linux runner and on the maintainer's Windows machine. What the search found, and
// how long it took, is saved as a text file with the generated files, which CI uploads.
public sealed class InstalledFontsTests
{
    private const string NoSuchFamily = "Maviray No Such Family";

    [Fact]
    public void TheInstalledFontsGiveAFamilyThatRegisters()
    {
        var installed = FontCatalog.Installed;

        // A search of its own, timed, since another test may have read Installed first.
        var watch = Stopwatch.StartNew();
        var searched = FontCatalog.Search(FontFolders.Standard(), standard: true);
        watch.Stop();
        GeneratedFiles.SaveAs(Encoding.UTF8.GetBytes(Summary(searched, watch.Elapsed)), ".txt");

        Assert.Equal(installed.Faces.Select(face => (face.Path, face.Index)), searched.Faces.Select(face => (face.Path, face.Index)));
        if (FontFolders.Current == FontPlatform.None)
        {
            Assert.Empty(installed.Faces);
            return;
        }

        Assert.NotEmpty(installed.Families);
        var first = installed.Families[0];
        Assert.NotNull(new FontRegistry().RegisterSystemFamily(first).Match(first, 400, italic: false));

        if (OperatingSystem.IsWindows())
        {
            Assert.Contains("Arial", installed.Families);
            Assert.Contains("Cambria", installed.Families);
            var match = new FontRegistry().RegisterSystemFamily("Cambria").Match("Cambria", 400, italic: false);
            Assert.NotNull(match);
            Assert.Equal(("Cambria", false), (match.Face.Font.PostScriptName, match.Substituted));
            var regular = Assert.Single(installed.Faces, face => face.Family == "Cambria" && face.Weight == FontWeight.Normal && !face.Italic);
            Assert.Equal(("cambria.ttc", 0), (Path.GetFileName(regular.Path).ToLowerInvariant(), regular.Index));
        }
    }

    [Fact]
    public void InstalledIsReadOnce()
    {
        const int Threads = 8;
        var seen = new FontCatalog[Threads];
        using var start = new Barrier(Threads);
        var threads = Enumerable.Range(0, Threads)
            .Select(i => new Thread(() =>
            {
                start.SignalAndWait();
                seen[i] = FontCatalog.Installed;
            }))
            .ToList();

        threads.ForEach(thread => thread.Start());
        threads.ForEach(thread => thread.Join());

        Assert.All(seen, catalog => Assert.Same(FontCatalog.Installed, catalog));
    }

    [Fact]
    public void AFamilyNoFontHasIsntInstalled()
    {
        var registry = new FontRegistry();

        Assert.False(registry.TryRegisterSystemFamily(NoSuchFamily));
        Assert.Empty(registry.Families);
        var exception = Assert.Throws<ArgumentException>(() => registry.RegisterSystemFamily(NoSuchFamily));
        Assert.Equal("family", exception.ParamName);
        Assert.StartsWith($"The family '{NoSuchFamily}' isn't installed: the catalog lists no face of it.", exception.Message, StringComparison.Ordinal);
    }

    // The platform, the folders, the counts, the search's time, what was skipped and why, and the families.
    private static string Summary(FontCatalog catalog, TimeSpan time)
    {
        var skippedFolders = catalog.Skipped.Where(skip => skip.Index is null && !File.Exists(skip.Path)).ToList();
        var skippedFiles = catalog.Skipped.Where(skip => skip.Index is null && File.Exists(skip.Path)).ToList();
        var skippedFaces = catalog.Skipped.Where(skip => skip.Index is not null).ToList();
        var filesRead = catalog.Faces.Select(face => face.Path)
            .Concat(skippedFiles.Concat(skippedFaces).Select(skip => skip.Path))
            .Distinct(StringComparer.Ordinal)
            .Count();

        var text = new StringBuilder();
        text.AppendLine(CultureInfo.InvariantCulture, $"Platform: {FontFolders.Current}");
        text.AppendLine("Folders:");
        foreach (var folder in catalog.Folders)
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"  {folder}");
        }

        text.AppendLine(CultureInfo.InvariantCulture, $"Search: {time.TotalMilliseconds:F0} ms");
        text.AppendLine(CultureInfo.InvariantCulture, $"Font files read: {filesRead}");
        text.AppendLine(CultureInfo.InvariantCulture, $"Faces listed: {catalog.Faces.Count}, from {catalog.Faces.Select(face => face.Path).Distinct(StringComparer.Ordinal).Count()} files");
        text.AppendLine(CultureInfo.InvariantCulture, $"Families: {catalog.Families.Count}");
        text.AppendLine(CultureInfo.InvariantCulture, $"Skipped: {skippedFolders.Count} folders, {skippedFiles.Count} files, {skippedFaces.Count} faces");
        foreach (var skip in catalog.Skipped)
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"  {skip.Path}{(skip.Index is { } index ? $" face {index}" : "")}: {skip.Reason}");
        }

        text.AppendLine("Families:");
        foreach (var family in catalog.Families)
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"  {family}");
        }

        return text.ToString();
    }
}
