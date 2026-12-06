using BenchmarkDotNet.Attributes;

namespace Maviray.Pdf.Benchmarks;

/// <summary>
/// Each scenario built with the library, the baseline, and with PDFsharp/MigraDoc, for time and allocations (BM-02; P3.1
/// plan, ruling 8). Each benchmark returns the document's bytes, so the work can't be optimised away. BenchmarkDotNet
/// derives from the class, so it isn't sealed. It runs in this process: BenchmarkDotNet's own build of the project fails
/// to copy Maviray.Pdf.Fonts.Default.dll from the intermediate folder it sets.
/// </summary>
[InProcess]
[MemoryDiagnoser]
public class ScenarioBenchmarks
{
    /// <summary>The scenario measured.</summary>
    [ParamsAllValues]
    public Scenario Scenario { get; set; }

    /// <summary>The scenario, built with the library.</summary>
    [Benchmark(Baseline = true)]
    public byte[] Maviray() => LibraryScenarios.Run(Scenario);

    /// <summary>The scenario, built with PDFsharp/MigraDoc.</summary>
    [Benchmark]
    public byte[] MigraDoc() => MigraDocScenarios.Run(Scenario);
}
