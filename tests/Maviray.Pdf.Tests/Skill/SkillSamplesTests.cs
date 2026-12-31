namespace Maviray.Pdf.Tests.Skill;

// Every C# block of the pages is a sample that a test runs, and every sample is on a page (plugin spec, SK-04). The other
// *SamplesTests classes hold the samples.
public sealed class SkillSamplesTests
{
    [Fact]
    public void EveryBlockIsASample()
    {
        var samples = SkillPages.Samples();
        var problems = new List<string>();
        foreach (var path in SkillPages.Paths)
        {
            foreach (var (line, code) in SkillPages.Blocks(path))
            {
                if (!samples.Values.Any(sample => sample.SequenceEqual(code)))
                {
                    problems.Add($"{path}, line {line}: {Difference(code, samples)}");
                }
            }
        }

        Assert.True(problems.Count == 0, string.Join('\n', problems));
    }

    [Fact]
    public void EverySampleIsShown()
    {
        var blocks = SkillPages.Paths.SelectMany(SkillPages.Blocks).ToList();

        Assert.All(
            SkillPages.Samples(),
            sample => Assert.True(blocks.Exists(block => block.Code.SequenceEqual(sample.Value)), $"No page shows the sample '{sample.Key}'."));
    }

    // Where the block leaves the sample that it follows the longest.
    private static string Difference(IReadOnlyList<string> code, IReadOnlyDictionary<string, IReadOnlyList<string>> samples)
    {
        if (samples.Count == 0)
        {
            return "no test has a sample.";
        }

        var (name, sample, same) = samples
            .Select(pair => (pair.Key, pair.Value, Same: code.Zip(pair.Value).TakeWhile(lines => lines.First == lines.Second).Count()))
            .MaxBy(pair => pair.Same);
        return $"the block isn't a sample. After {same} lines it differs from '{name}':\n  page: {At(code, same)}\n  test: {At(sample, same)}";
    }

    private static string At(IReadOnlyList<string> lines, int index) => index < lines.Count ? lines[index] : "(no line)";
}
