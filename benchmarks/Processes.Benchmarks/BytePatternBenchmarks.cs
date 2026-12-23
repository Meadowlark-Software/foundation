using BenchmarkDotNet.Attributes;

namespace Meadowlark.Foundation.Processes.Benchmarks;

/// <summary>Measures the byte-pattern matcher over a synthetic module image.</summary>
/// <remarks>The two patterns differ only in one wildcard, so the difference in their times is its cost.</remarks>
[MemoryDiagnoser]
public class BytePatternBenchmarks
{
    private const int RegionSize = 4 << 20;

    private readonly byte[] _region = new byte[RegionSize];

    private BytePattern _literal = null!; // Set in Setup, which runs before any benchmark.
    private BytePattern _wildcard = null!; // Set in Setup, which runs before any benchmark.

    [GlobalSetup]
    public void Setup()
    {
        new Random(23).NextBytes(_region);

        // Both patterns match these bytes at the very end of the region, so both scan all of it.
        byte[] bytes = [0x48, 0x8B, 0x05, 0x10, 0x20, 0x30, 0x40, 0x48, 0x85, 0xC0, 0xC3];
        bytes.CopyTo(_region, RegionSize - bytes.Length);

        _literal = BytePattern.Parse("48 8B 05 10 20 30 40 48 85 C0 C3");
        _wildcard = BytePattern.Parse("48 8B 05 ?? 20 30 40 48 85 C0 C3");
    }

    [Benchmark(Baseline = true)]
    public int FindFirstLiteral() => _literal.FindFirst(_region);

    [Benchmark]
    public int FindFirstWildcard() => _wildcard.FindFirst(_region);
}
