using BenchmarkDotNet.Attributes;

namespace Meadowlark.Foundation.Processes.Benchmarks;

/// <summary>Measures the search for a byte sequence, such as a name, at any offset.</summary>
[MemoryDiagnoser]
public class FindSequenceBenchmarks : ScanBenchmarkBase
{
    [Benchmark(Baseline = true)]
    public int PlainLoop()
    {
        var hits = 0;

        foreach (var chunk in PlainChunks)
        {
            for (var offset = 0; offset + Needle.Length <= chunk.Length; offset++)
            {
                if (chunk.AsSpan(offset, Needle.Length).SequenceEqual(Needle))
                {
                    hits++;
                }
            }
        }

        return hits;
    }

    [Benchmark]
    public int ChunkedSearch() =>
        ChunkedScan.FindSequence(SequencePlan, SequenceReader, Needle, maximum: 8).Offsets.Count;
}
