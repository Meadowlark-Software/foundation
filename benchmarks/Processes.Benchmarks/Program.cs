using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using Meadowlark.Foundation.Processes.Benchmarks;

// Relative to the working directory; run the benchmarks from the repository root, where Git ignores artifacts/.
const string ArtifactsPath = "artifacts/benchmarks";

var config = DefaultConfig.Instance
    .WithArtifactsPath(ArtifactsPath)
    .AddJob(Job.Default
        .WithWarmupCount(3)
        .WithIterationCount(5));

BenchmarkSwitcher.FromAssembly(typeof(ScanBenchmarkBase).Assembly).Run(args, config);
