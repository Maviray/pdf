using BenchmarkDotNet.Reports;

namespace Maviray.Pdf.Benchmarks;

/// <summary>
/// The benchmark program's exit code after a BenchmarkDotNet run, so a script that runs it sees a failure: BenchmarkDotNet
/// itself reports one only in its log.
/// </summary>
public static class BenchmarkExitCode
{
    /// <summary>1 when BenchmarkDotNet refused the run or a benchmark failed, and 0 otherwise.</summary>
    public static int Of(Summary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        return summary.HasCriticalValidationErrors || summary.Reports.Any(report => !report.Success) ? 1 : 0;
    }
}
