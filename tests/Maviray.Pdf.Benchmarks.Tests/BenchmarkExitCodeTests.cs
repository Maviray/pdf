using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Environments;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Loggers;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.Emit;

namespace Maviray.Pdf.Benchmarks.Tests;

// The benchmark program's exit code, so a script or a CI step that runs it sees a failed benchmark. Each test runs
// BenchmarkDotNet in this process, once, without changing the machine's power plan or keeping a log.
public sealed class BenchmarkExitCodeTests
{
    [Fact]
    public void AFailedBenchmarkExitsWithOne() =>
        Assert.Equal(1, BenchmarkExitCode.Of(BenchmarkRunner.Run<FailingBenchmark>(Config())));

    [Fact]
    public void BenchmarksThatPassExitWithZero() =>
        Assert.Equal(0, BenchmarkExitCode.Of(BenchmarkRunner.Run<PassingBenchmark>(Config())));

    private static ManualConfig Config() =>
        ManualConfig.CreateEmpty()
            .AddJob(Job.Dry.WithToolchain(InProcessEmitToolchain.Instance).WithPowerPlan(PowerPlan.UserPowerPlan))
            .AddLogger(NullLogger.Instance)
            .AddColumnProvider(DefaultColumnProviders.Instance)
            .WithOption(ConfigOptions.DisableLogFile, true)
            .WithArtifactsPath(Path.Combine(AppContext.BaseDirectory, "BenchmarkDotNet.Artifacts"));
}
