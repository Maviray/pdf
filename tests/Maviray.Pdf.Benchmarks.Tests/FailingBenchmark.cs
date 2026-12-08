using BenchmarkDotNet.Attributes;

namespace Maviray.Pdf.Benchmarks.Tests;

/// <summary>A benchmark that always throws, for the exit code's tests.</summary>
public class FailingBenchmark
{
    [Benchmark]
    public int Fails() => throw new InvalidOperationException("This benchmark fails on purpose.");
}
