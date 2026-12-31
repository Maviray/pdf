using System.Text;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Text;

namespace Maviray.Pdf.Tests.Skill;

// What Claude Code needs of a skill's pages, and what the plugin spec asks of them (SK-02).
public sealed class SkillPagesTests
{
    private const int MainPageLimit = 12_288;

    private const int DescriptionLimit = 1_024;

    private static readonly Regex Link = new(@"\]\((?<target>[^)\s]+)\)");

    [Fact]
    public void TheSkillIsNamedAfterItsFolder() => Assert.Equal(Path.GetFileName(SkillPages.Root), Header("name"));

    [Theory]
    [InlineData("PDF")]
    [InlineData("invoice")]
    [InlineData("e-invoice")]
    [InlineData("report")]
    [InlineData("Maviray.Pdf")]
    public void TheDescriptionHoldsTheWordsOfARequest(string word)
    {
        var description = Header("description");

        Assert.StartsWith("Use when ", description, StringComparison.Ordinal);
        Assert.InRange(description.Length, 1, DescriptionLimit);
        Assert.Contains(word, description, StringComparison.Ordinal);
    }

    [Fact]
    public void TheMainPageIsShort() =>
        Assert.InRange(Encoding.UTF8.GetByteCount(SkillPages.Text(SkillPages.Main)), 1, MainPageLimit);

    [Fact]
    public void ThePagesAreAscii() => Assert.All(SkillPages.Paths, path => Assert.All(
        SkillPages.Text(path).Split('\n').Select((line, index) => (Number: index + 1, Text: line)),
        line => Assert.True(line.Text.All(char.IsAscii), $"{path}, line {line.Number}: {line.Text}")));

    [Fact]
    public void EveryLinkLeadsToAPage() => Assert.All(
        SkillPages.Paths,
        path => Assert.All(Links(path), target =>
        {
            var folder = Path.GetDirectoryName(Path.Combine(SkillPages.Root, path))!;
            Assert.True(File.Exists(Path.Combine(folder, target)), $"{path} links to {target}, which doesn't exist.");
        }));

    [Fact]
    public void TheMainPageLinksEveryOther() => Assert.Equal(
        SkillPages.Paths.Where(path => path != SkillPages.Main),
        Links(SkillPages.Main).Distinct().Order(StringComparer.Ordinal));

    [Fact]
    public void TheFreeUsesAreTheReadmes()
    {
        var readme = File.ReadAllText(RepositoryFiles.PathOf("README.md")).ReplaceLineEndings("\n");
        var uses = readme.Split("Use is free in these cases:\n\n")[1].Split("\n\n")[0];

        Assert.Equal(4, uses.Split('\n').Length);
        Assert.Contains($"Use is free in these cases:\n\n{uses}\n\n", SkillPages.Text("references/installing.md"), StringComparison.Ordinal);
    }

    // The targets of a page's links into the repository.
    private static IEnumerable<string> Links(string path) => SkillPages.Prose(path)
        .SelectMany(line => Link.Matches(line.Text))
        .Select(match => match.Groups["target"].Value.Split('#')[0])
        .Where(target => target.Length > 0 && !target.Contains("://", StringComparison.Ordinal));

    // A value of the main page's front matter, whose lines are "name: value", with a folded value's lines indented below it.
    private static string Header(string name)
    {
        var lines = SkillPages.Text(SkillPages.Main).Split('\n');
        Assert.Equal("---", lines[0]);
        var header = lines[1..Array.IndexOf(lines, "---", 1)];
        var at = Array.FindIndex(header, line => line.StartsWith(name + ":", StringComparison.Ordinal));
        Assert.True(at >= 0, $"{SkillPages.Main} has no '{name}'.");
        var folded = header.Skip(at + 1).TakeWhile(line => line.StartsWith("  ", StringComparison.Ordinal)).Select(line => line.Trim());
        var value = header[at][(name.Length + 1)..].Trim();
        return value == ">-" ? string.Join(' ', folded) : value;
    }
}
