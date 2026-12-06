using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;

namespace Maviray.Pdf.Benchmarks.Tests;

// The allocation guard's comparison and its ceilings file (P3 kerning, ligatures and benchmarks spec, BM-04; P3.1 plan,
// ruling 9).
public sealed class AllocationGuardTests
{
    [Fact]
    public void AScenarioOverItsCeilingFails() =>
        Assert.Equal(
            ["invoice: 1,000 bytes, over its ceiling of 900"],
            AllocationGuard.Failures(new Dictionary<string, long> { ["invoice"] = 1000 }, new Dictionary<string, long> { ["invoice"] = 900 }));

    [Fact]
    public void AScenarioAtOrUnderItsCeilingPasses() =>
        Assert.Empty(AllocationGuard.Failures(
            new Dictionary<string, long> { ["invoice"] = 900, ["report"] = 10 },
            new Dictionary<string, long> { ["invoice"] = 900, ["report"] = 11 }));

    [Fact]
    public void AScenarioWithoutACeilingFails() =>
        Assert.Equal(
            ["table: 5,000 bytes, and no ceiling"],
            AllocationGuard.Failures(new Dictionary<string, long> { ["table"] = 5000 }, new Dictionary<string, long>()));

    // A ceiling left behind when a scenario is renamed fails, rather than passing silently.
    [Fact]
    public void ACeilingWithoutAScenarioFails() =>
        Assert.Equal(
            ["tables: a ceiling of 5,500, and no such scenario"],
            AllocationGuard.Failures(
                new Dictionary<string, long> { ["table"] = 5000 },
                new Dictionary<string, long> { ["table"] = 5500, ["tables"] = 5500 }));

    [Fact]
    public void FailuresAreFollowedByTheGuide()
    {
        var output = new StringWriter();

        AllocationGuard.WriteFailures(["invoice: 1,000 bytes, over its ceiling of 900"], output, annotate: false);

        Assert.Equal(
            ["Failed: invoice: 1,000 bytes, over its ceiling of 900", "See docs/qa/guides/benchmarks.md for how a ceiling is set."],
            Lines(output));
    }

    // On GitHub Actions each failure is an error annotation, which the pull request's checks show.
    [Fact]
    public void AnnotatedFailuresAreErrorCommands()
    {
        var output = new StringWriter();

        AllocationGuard.WriteFailures(["table: 5,000 bytes, and no ceiling", "report: 9 bytes, over its ceiling of 8"], output, annotate: true);

        Assert.Equal(
            [
                "::error title=Allocation guard::table: 5,000 bytes, and no ceiling",
                "::error title=Allocation guard::report: 9 bytes, over its ceiling of 8",
                "See docs/qa/guides/benchmarks.md for how a ceiling is set.",
            ],
            Lines(output));
    }

    [Fact]
    public void NoFailuresWriteNothing()
    {
        var output = new StringWriter();

        AllocationGuard.WriteFailures([], output, annotate: true);

        Assert.Empty(output.ToString());
    }

    // A guide moved or renamed would leave every failure pointing nowhere.
    [Fact]
    public void TheGuideTheFailuresNameExists()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Maviray.Pdf.slnx")))
        {
            folder = folder.Parent;
        }

        Assert.NotNull(folder);
        Assert.True(File.Exists(Path.Combine(folder.FullName, AllocationGuard.Guide)), AllocationGuard.Guide);
    }

    // Work moved to another thread still counts toward a scenario's allocations.
    [Fact]
    public void AllocationsOnAnotherThreadAreCounted() =>
        Assert.InRange(AllocationGuard.Measure(MadeOnAnotherThread), 1_000_000, long.MaxValue);

    [Fact]
    public void TheCeilingsAreRead()
    {
        var path = Write("""{ "invoice": 928022, "report": 112700000 }""");

        var ceilings = AllocationCeilings.Read(path);

        Assert.Equal(2, ceilings.Count);
        Assert.Equal(928022, ceilings["invoice"]);
        Assert.Equal(112700000, ceilings["report"]);
    }

    [Theory]
    [InlineData("""["invoice"]""")]
    [InlineData("""{ "invoice": "many" }""")]
    [InlineData("""{ "invoice": 1.5 }""")]
    [InlineData("not JSON")]
    public void AFileThatIsntAnObjectOfWholeNumbersIsRefused(string json)
    {
        var path = Write(json);

        var error = Assert.Throws<InvalidDataException>(() => AllocationCeilings.Read(path));

        Assert.Contains(path, error.Message, StringComparison.Ordinal);
    }

    private static string[] Lines(StringWriter output) =>
        output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

    private static byte[] MadeOnAnotherThread()
    {
        byte[]? made = null;
        var thread = new Thread(() => made = new byte[1_000_000]);
        thread.Start();
        thread.Join();
        return made!;
    }

    // Named by the content's SHA-256, so every run writes the same files: string.GetHashCode differs from run to run.
    private static string Write(string json, [CallerMemberName] string name = "")
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "generated", nameof(AllocationGuardTests));
        Directory.CreateDirectory(folder);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)), 0, 4);
        var path = Path.Combine(folder, $"{name}-{hash}.json");
        File.WriteAllText(path, json);
        return path;
    }
}
