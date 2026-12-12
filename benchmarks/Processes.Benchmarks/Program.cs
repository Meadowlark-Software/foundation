using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using Meadowlark.Foundation.Processes.Benchmarks;

// Relative to the working directory, the repository root as docs/map.md runs it; Git ignores artifacts/.
const string ArtifactsPath = "artifacts/benchmarks";

var config = DefaultConfig.Instance
    .WithArtifactsPath(ArtifactsPath)
    .AddJob(Job.Default
        .WithWarmupCount(3)
        .WithIterationCount(5));

BenchmarkSwitcher.FromAssembly(typeof(ScanBenchmarkBase).Assembly).Run(args, config);
