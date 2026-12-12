using System.Buffers.Binary;
using BenchmarkDotNet.Attributes;

namespace Meadowlark.Foundation.Processes.Benchmarks;

/// <summary>The search for structures that hold a given address in a field.</summary>
/// <remarks>
/// The plain loop misses a structure that crosses two chunks, so compare the two for time and not for hits.
/// </remarks>
[MemoryDiagnoser]
public class FindChildrenBenchmarks : ScanBenchmarkBase
{
    [Benchmark(Baseline = true)]
    public int PlainLoop()
    {
        Span<byte> needle = stackalloc byte[sizeof(long)];
        BinaryPrimitives.WriteInt64LittleEndian(needle, Parent);
        var hits = 0;

        foreach (var chunk in PlainChunks)
        {
            for (var offset = 0; offset + sizeof(long) <= chunk.Length; offset += sizeof(long))
            {
                if (!chunk.AsSpan(offset, sizeof(long)).SequenceEqual(needle))
                {
                    continue;
                }

                foreach (var _ in ChildSearch.StartsWithin(chunk.Length, offset, ChildSpan, BackOffsets))
                {
                    hits++;
                }
            }
        }

        return hits;
    }

    [Benchmark]
    public int ChunkedSearch() =>
        ChunkedScan.FindChildren(ChildPlan, ChildReader, Parent, ChildSpan, BackOffsets, maximum: 32).Hits.Count;
}
