using System.Globalization;

namespace Maviray.Pdf.Benchmarks;

/// <summary>
/// The allocation guard (P3 kerning, ligatures and benchmarks spec, BM-04; P3.1 plan, rulings 8 and 9): each of the
/// library's scenarios is run two times to warm up, then three times, and the most bytes one of those runs allocated is
/// compared with the scenario's ceiling. Allocations are steady from run to run, where timings on a shared runner aren't.
/// </summary>
public static class AllocationGuard
{
    /// <summary>
    /// One line for each scenario over its ceiling or without one, and for each ceiling no scenario has, by name.
    /// </summary>
    public static IReadOnlyList<string> Failures(IReadOnlyDictionary<string, long> allocated, IReadOnlyDictionary<string, long> ceilings)
    {
        var failures = new List<string>();
        foreach (var (name, bytes) in allocated.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            if (!ceilings.TryGetValue(name, out var ceiling))
            {
                failures.Add(string.Create(CultureInfo.InvariantCulture, $"{name}: {bytes:N0} bytes, and no ceiling"));
            }
            else if (bytes > ceiling)
            {
                failures.Add(string.Create(CultureInfo.InvariantCulture, $"{name}: {bytes:N0} bytes, over its ceiling of {ceiling:N0}"));
            }
        }

        foreach (var (name, ceiling) in ceilings.Where(pair => !allocated.ContainsKey(pair.Key)).OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            failures.Add(string.Create(CultureInfo.InvariantCulture, $"{name}: a ceiling of {ceiling:N0}, and no such scenario"));
        }

        return failures;
    }

    /// <summary>
    /// The most bytes one of three runs of <paramref name="make"/> allocates, after two runs to warm up. The whole process
    /// is counted, so work moved to another thread still counts; the guard runs in a process of its own.
    /// </summary>
    public static long Measure(Func<byte[]> make)
    {
        ArgumentNullException.ThrowIfNull(make);
        make();
        make();
        var most = 0L;
        for (var run = 0; run < 3; run++)
        {
            var before = GC.GetTotalAllocatedBytes(precise: true);
            make();
            most = Math.Max(most, GC.GetTotalAllocatedBytes(precise: true) - before);
        }

        return most;
    }

    /// <summary>
    /// Measures every scenario of the library, prints each figure and every failure to <paramref name="output"/>, and
    /// returns the exit code: 1 when something failed and <paramref name="failOnExcess"/> is set, as in CI, and 0 otherwise.
    /// </summary>
    public static int Run(string ceilingsPath, TextWriter output, bool failOnExcess)
    {
        ArgumentNullException.ThrowIfNull(output);
        var ceilings = AllocationCeilings.Read(ceilingsPath);
        var allocated = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var scenario in Enum.GetValues<Scenario>())
        {
            var name = scenario.ToString().ToLowerInvariant();
            allocated[name] = Measure(() => LibraryScenarios.Run(scenario));
            var limit = ceilings.TryGetValue(name, out var ceiling) ? string.Create(CultureInfo.InvariantCulture, $"its ceiling {ceiling:N0}") : "no ceiling";
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{name}: {allocated[name]:N0} bytes; {limit}"));
        }

        var failures = Failures(allocated, ceilings);
        foreach (var failure in failures)
        {
            output.WriteLine("Failed: " + failure);
        }

        return failures.Count > 0 && failOnExcess ? 1 : 0;
    }
}
