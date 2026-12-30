using System.IO.Compression;
using System.Xml.Linq;
using Maviray.Pdf.Tests.Text;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.FontsDefault;

// The packages (L-15, HY-03, SF-01, IF-01): `dotnet pack` builds each from the build this test run uses, and each carries
// what the spec lists. The default fonts, hyphenation, system fonts and images packages depend on Maviray.Pdf at exactly
// their own version. The first two hold their fonts and patterns only inside their DLLs, and the system fonts package
// holds no font. It and the images package ship their XML docs. The core holds no pattern files at all.
public sealed class PackageTests
{
    private const string Version = "9.9.9-pack";

#if DEBUG
    private const string Configuration = "Debug";
#else
    private const string Configuration = "Release";
#endif

    [Fact]
    public void ThePackagesPack()
    {
        var output = Directory.CreateTempSubdirectory("maviray-pack-");
        try
        {
            Pack("src/Maviray.Pdf/Maviray.Pdf.csproj", output.FullName);
            Pack("src/Maviray.Pdf.Fonts.Default/Maviray.Pdf.Fonts.Default.csproj", output.FullName);
            Pack("src/Maviray.Pdf.Hyphenation/Maviray.Pdf.Hyphenation.csproj", output.FullName);
            Pack("src/Maviray.Pdf.Fonts.System/Maviray.Pdf.Fonts.System.csproj", output.FullName);
            Pack("src/Maviray.Pdf.Images/Maviray.Pdf.Images.csproj", output.FullName);

            using var core = ZipFile.OpenRead(Path.Combine(output.FullName, $"Maviray.Pdf.{Version}.nupkg"));
            using var fonts = ZipFile.OpenRead(Path.Combine(output.FullName, $"Maviray.Pdf.Fonts.Default.{Version}.nupkg"));
            using var hyphenation = ZipFile.OpenRead(Path.Combine(output.FullName, $"Maviray.Pdf.Hyphenation.{Version}.nupkg"));
            using var system = ZipFile.OpenRead(Path.Combine(output.FullName, $"Maviray.Pdf.Fonts.System.{Version}.nupkg"));
            using var images = ZipFile.OpenRead(Path.Combine(output.FullName, $"Maviray.Pdf.Images.{Version}.nupkg"));
            var coreEntries = core.Entries.Select(entry => entry.FullName).ToHashSet(StringComparer.Ordinal);
            var fontEntries = fonts.Entries.Select(entry => entry.FullName).ToHashSet(StringComparer.Ordinal);
            var hyphenationEntries = hyphenation.Entries.Select(entry => entry.FullName).ToHashSet(StringComparer.Ordinal);
            var systemEntries = system.Entries.Select(entry => entry.FullName).ToHashSet(StringComparer.Ordinal);

            Assert.Superset(Set("lib/net10.0/Maviray.Pdf.dll", "README.md", "LICENSE", "THIRD-PARTY-NOTICES.md"), coreEntries);
            Assert.Superset(Set("lib/net10.0/Maviray.Pdf.Fonts.Default.dll", "README.md", "LICENSE", "THIRD-PARTY-NOTICES.md", "OFL.txt"), fontEntries);
            Assert.DoesNotContain(fontEntries, entry => entry.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase));
            Assert.Equal([("Maviray.Pdf", $"[{Version}]")], Dependencies(fonts.GetEntry("Maviray.Pdf.Fonts.Default.nuspec")!));

            Assert.Superset(Set("lib/net10.0/Maviray.Pdf.Hyphenation.dll", "README.md", "LICENSE", "THIRD-PARTY-NOTICES.md"), hyphenationEntries);
            Assert.DoesNotContain(hyphenationEntries, entry => entry.EndsWith(".tex", StringComparison.OrdinalIgnoreCase));
            Assert.Equal([("Maviray.Pdf", $"[{Version}]")], Dependencies(hyphenation.GetEntry("Maviray.Pdf.Hyphenation.nuspec")!));
            Assert.Equal(File.ReadAllBytes(RepositoryFiles.PathOf("THIRD-PARTY-NOTICES.md")), Bytes(hyphenation.GetEntry("THIRD-PARTY-NOTICES.md")!));
            Assert.DoesNotContain(coreEntries, entry => entry.EndsWith(".tex", StringComparison.OrdinalIgnoreCase));

            Assert.Superset(
                Set("lib/net10.0/Maviray.Pdf.Fonts.System.dll", "lib/net10.0/Maviray.Pdf.Fonts.System.xml", "README.md", "LICENSE", "THIRD-PARTY-NOTICES.md"),
                systemEntries);
            string[] fontExtensions = [".ttf", ".otf", ".ttc", ".otc"];
            Assert.DoesNotContain(systemEntries, entry => fontExtensions.Any(extension => entry.EndsWith(extension, StringComparison.OrdinalIgnoreCase)));
            Assert.Equal([("Maviray.Pdf", $"[{Version}]")], Dependencies(system.GetEntry("Maviray.Pdf.Fonts.System.nuspec")!));

            Assert.Superset(
                Set("lib/net10.0/Maviray.Pdf.Images.dll", "lib/net10.0/Maviray.Pdf.Images.xml", "README.md", "LICENSE", "THIRD-PARTY-NOTICES.md"),
                images.Entries.Select(entry => entry.FullName).ToHashSet(StringComparer.Ordinal));
            Assert.Equal([("Maviray.Pdf", $"[{Version}]")], Dependencies(images.GetEntry("Maviray.Pdf.Images.nuspec")!));
        }
        finally
        {
            output.Delete(recursive: true);
        }
    }

    // Packs a project from its existing build. No build server or reused node outlives the command, because one would
    // hold the output pipes open after it exits.
    private static void Pack(string project, string output)
    {
        var result = ExternalTool.RunFile(
            ExternalTool.Locate("dotnet", "Install the .NET SDK to run this check."),
            "pack", RepositoryFiles.PathOf(project), "--no-build", "--nologo", "--disable-build-servers", "-nodeReuse:false", "-maxCpuCount:1",
            "-c", Configuration, "-o", output, $"-p:Version={Version}");

        Assert.True(result.ExitCode == 0, $"dotnet pack {project} failed:\n{result.StandardOutput}\n{result.StandardError}");
    }

    private static HashSet<string> Set(params string[] entries) => new(entries, StringComparer.Ordinal);

    private static byte[] Bytes(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    private static List<(string Id, string Version)> Dependencies(ZipArchiveEntry nuspec)
    {
        using var stream = nuspec.Open();
        return [.. XDocument.Load(stream).Descendants()
            .Where(element => element.Name.LocalName == "dependency")
            .Select(element => ((string)element.Attribute("id")!, (string)element.Attribute("version")!))];
    }
}
