using Maviray.Pdf.Tests.Text;

namespace Maviray.Pdf.Tests.Skill;

/// <summary>
/// The pages of the plugin's skill, and the samples that its tests run (plugin spec, SK-04). A sample is what stands between
/// the comments <c>skill begin: name</c> and <c>skill end: name</c> in a <c>*SamplesTests.cs</c> file of this folder.
/// </summary>
internal static class SkillPages
{
    /// <summary>The skill's main page.</summary>
    public const string Main = "SKILL.md";

    private const string Folder = "plugins/maviray-pdf/skills/maviray-pdf";

    private const string Tests = "tests/Maviray.Pdf.Tests/Skill";

    private const string Begin = "// skill begin: ";

    private const string End = "// skill end: ";

    /// <summary>The languages that a fenced block of the pages may name.</summary>
    private static readonly string[] Languages = ["bash", "csharp", "dockerfile", "text", "xml", "yaml"];

    /// <summary>The skill's folder.</summary>
    public static string Root { get; } = RepositoryFiles.PathOf(Folder);

    /// <summary>The pages, relative to the skill's folder, with <c>/</c> between folders.</summary>
    public static IReadOnlyList<string> Paths { get; } =
    [
        .. Directory.EnumerateFiles(Root, "*.md", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(Root, file).Replace('\\', '/'))
            .Order(StringComparer.Ordinal),
    ];

    /// <summary>A page's text, with <c>\n</c> at the end of each line.</summary>
    public static string Text(string path) => File.ReadAllText(Path.Combine(Root, path)).ReplaceLineEndings("\n");

    /// <summary>A page's C# blocks, each with the number of its first line of code.</summary>
    public static IReadOnlyList<(int Line, IReadOnlyList<string> Code)> Blocks(string path) =>
        [.. Fences(path).Where(fence => fence.Language == "csharp").Select(fence => (fence.Line, fence.Code))];

    /// <summary>A page's lines outside its fenced blocks, each with its number.</summary>
    public static IReadOnlyList<(int Line, string Text)> Prose(string path)
    {
        var fenced = Fences(path)
            .SelectMany(fence => Enumerable.Range(fence.Line - 1, fence.Code.Count + 2))
            .ToHashSet();
        return [.. Text(path).Split('\n').Select((text, index) => (Line: index + 1, Text: text)).Where(line => !fenced.Contains(line.Line))];
    }

    /// <summary>The samples by name, each without its common indentation.</summary>
    /// <exception cref="InvalidDataException">A sample isn't closed, or two have one name.</exception>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Samples()
    {
        var samples = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(RepositoryFiles.PathOf(Tests), "*SamplesTests.cs"))
        {
            var lines = File.ReadAllText(file).ReplaceLineEndings("\n").Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                if (!lines[i].TrimStart().StartsWith(Begin, StringComparison.Ordinal))
                {
                    continue;
                }

                var name = lines[i].Trim()[Begin.Length..];
                var end = Array.FindIndex(lines, i, line => line.Trim() == End + name);
                if (end < 0 || !samples.TryAdd(name, WithoutIndentation(lines[(i + 1)..end])))
                {
                    throw new InvalidDataException(
                        $"{Path.GetFileName(file)}, line {i + 1}: the sample '{name}' isn't closed, or its name is taken.");
                }

                i = end;
            }
        }

        return samples;
    }

    private static List<(string Language, int Line, IReadOnlyList<string> Code)> Fences(string path)
    {
        var fences = new List<(string, int, IReadOnlyList<string>)>();
        var lines = Text(path).Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (!lines[i].StartsWith("```", StringComparison.Ordinal))
            {
                continue;
            }

            var language = lines[i][3..];
            var end = Array.IndexOf(lines, "```", i + 1);
            if (end < 0 || !Languages.Contains(language))
            {
                throw new InvalidDataException(
                    $"{path}, line {i + 1}: a block isn't closed, or its language isn't one of {string.Join(", ", Languages)}.");
            }

            fences.Add((language, i + 2, lines[(i + 1)..end]));
            i = end;
        }

        return fences;
    }

    private static IReadOnlyList<string> WithoutIndentation(string[] lines)
    {
        var indent = lines.Where(line => line.Length > 0).Min(line => line.Length - line.TrimStart(' ').Length);
        return [.. lines.Select(line => line.Length > 0 ? line[indent..] : line)];
    }
}
