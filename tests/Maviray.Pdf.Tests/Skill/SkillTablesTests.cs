using System.Text.RegularExpressions;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Skill;

// The pages' lists that have to be complete: each holds every value that the library knows, and no other.
public sealed class SkillTablesTests
{
    private const string EInvoices = "references/e-invoices-and-pdf-a.md";

    [Fact]
    public void EveryProfileOfAnEInvoiceIsListed() => Assert.Equal(
        FacturXProfile.All.Select(profile => $"| {profile.ConformanceLevel} | \"{profile.Guideline}\" |"),
        Rows(EInvoices, "| Profile | Guideline |"));

    [Fact]
    public void EveryKindOfDiagnosticIsListed() => AssertNames<DiagnosticKind>(Rows(EInvoices, "| `DiagnosticKind` |"));

    [Fact]
    public void EveryFitOfAnImageIsListed() =>
        AssertNames<ImageFit>(Rows("references/images-and-drawing.md", "| `ImageFit` |"));

    [Fact]
    public void EveryNumberFormatIsListed()
    {
        const string Start = "- `NumberFormat` has ";
        var line = Assert.Single(Lines("references/navigation.md"), line => line.StartsWith(Start, StringComparison.Ordinal));

        AssertNames<NumberFormat>(line[Start.Length..].Split(new[] { ", ", " and " }, StringSplitOptions.None));
    }

    // Each text starts with a name in code style.
    private static void AssertNames<TEnum>(IEnumerable<string> texts)
        where TEnum : struct, Enum =>
        Assert.Equal(
            Enum.GetNames<TEnum>().Order(StringComparer.Ordinal),
            texts.Select(text => Regex.Match(text, "^(?:\\| )?`(?<name>\\w+)`").Groups["name"].Value).Order(StringComparer.Ordinal));

    // The rows of the table whose heading starts so, without the heading and the line under it.
    private static IEnumerable<string> Rows(string path, string heading) =>
        Lines(path)
            .SkipWhile(line => !line.StartsWith(heading, StringComparison.Ordinal))
            .Skip(2)
            .TakeWhile(line => line.StartsWith('|'));

    private static string[] Lines(string path) => SkillPages.Text(path).Split('\n');
}
