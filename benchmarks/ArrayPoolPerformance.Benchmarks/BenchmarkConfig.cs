using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Exporters;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Toolchains.InProcess;
using BenchmarkDotNet.Toolchains.InProcess.Emit;

namespace ArrayPoolPerformance.Benchmarks;

/// <summary>
/// Release job with an explicit warmup and several measured iterations.
/// MemoryDiagnoser records allocated bytes and gen0/gen1/gen2 collections.
/// </summary>
internal sealed class BenchmarkConfig : ManualConfig
{
    public BenchmarkConfig()
    {
        // BenchmarkDotNet 0.15.8 throws from its SDK validator because it has no
        // runtime moniker for .NET 11. The in-process toolchain still executes on
        // the installed runtime. It does not create a separate benchmark process.
        AddJob(Job.Default
            .WithToolchain(InProcessEmitToolchain.Instance)
            .WithWarmupCount(3)
            .WithIterationCount(6)
            .WithLaunchCount(1)
            .WithId("net11-inprocess"));
        AddValidator(InProcessValidator.DontFailOnError);
        AddDiagnoser(MemoryDiagnoser.Default);
        AddExporter(MarkdownExporter.GitHub);
        AddColumnProvider(DefaultColumnProviders.Instance);

        string artifacts = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..",
            "BenchmarkDotNet.Artifacts"));
        WithArtifactsPath(artifacts);
    }
}
