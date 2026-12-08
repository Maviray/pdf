using BenchmarkDotNet.Attributes;

namespace Maviray.Pdf.Benchmarks.Tests;

/// <summary>A benchmark that always passes, for the exit code's tests.</summary>
public class PassingBenchmark
{
    [Benchmark]
    public int Passes() => 42;
}
