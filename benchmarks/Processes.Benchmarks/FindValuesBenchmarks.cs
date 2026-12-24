using System.Buffers.Binary;
using BenchmarkDotNet.Attributes;

namespace Meadowlark.Foundation.Processes.Benchmarks;

/// <summary>Measures the search for any of a set of pointers at 8-byte-aligned offsets.</summary>
[MemoryDiagnoser]
public class FindValuesBenchmarks : ScanBenchmarkBase
{
    private static readonly IReadOnlySet<long> Several =
        new HashSet<long> { Parent, Parent + 0x1000, Parent + 0x2000, Parent + 0x3000 };

    [Benchmark(Baseline = true)]
    public int PlainLoop()
    {
        var hits = 0;

        foreach (var chunk in PlainChunks)
        {
            for (var offset = 0; offset + sizeof(long) <= chunk.Length; offset += sizeof(long))
            {
                if (Wanted.Contains(BinaryPrimitives.ReadInt64LittleEndian(chunk.AsSpan(offset, sizeof(long)))))
                {
                    hits++;
                }
            }
        }

        return hits;
    }

    [Benchmark]
    public int ChunkedSearch() =>
        ChunkedScan.FindValues(ValuePlan, ValueReader, Wanted, maximum: 8).Hits.Count;

    [Benchmark]
    public int ChunkedSearchForSeveral() =>
        ChunkedScan.FindValues(ValuePlan, ValueReader, Several, maximum: 8).Hits.Count;

    [Benchmark]
    public int ChunkedSearchInRange() =>
        ChunkedScan.FindValuesInRange(ValuePlan, ValueReader, Parent, length: 0x1000, maximum: 8).Hits.Count;
}
