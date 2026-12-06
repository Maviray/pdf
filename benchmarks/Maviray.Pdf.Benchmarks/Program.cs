using System.Globalization;
using BenchmarkDotNet.Running;
using Maviray.Pdf.Benchmarks;

// The benchmarks' entry point (P3.1 plan, ruling 8; docs/qa/guides/benchmarks.md):
// - no arguments, or BenchmarkDotNet's: run ScenarioBenchmarks;
// - guard: compare each of the library's scenarios' allocations with benchmarks/allocation-ceilings.json. It fails the
//   run only where CI is true, as GitHub sets it, so a figure from another platform never blocks a local run;
// - sizes: print each scenario's file size, for both libraries.
return args switch
{
    ["guard"] => AllocationGuard.Run(
        Path.Combine(AppContext.BaseDirectory, "allocation-ceilings.json"),
        Console.Out,
        string.Equals(Environment.GetEnvironmentVariable("CI"), "true", StringComparison.OrdinalIgnoreCase)),
    ["sizes"] => Sizes(),
    _ => Benchmarks(args),
};

static int Sizes()
{
    foreach (var scenario in Enum.GetValues<Scenario>())
    {
        Console.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"{scenario.ToString().ToLowerInvariant()}: {LibraryScenarios.Run(scenario).Length:N0} bytes with Maviray.Pdf, {MigraDocScenarios.Run(scenario).Length:N0} bytes with MigraDoc"));
    }

    return 0;
}

static int Benchmarks(string[] args)
{
    BenchmarkRunner.Run<ScenarioBenchmarks>(args: args);
    return 0;
}
