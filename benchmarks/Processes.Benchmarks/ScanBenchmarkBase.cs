using System.Buffers.Binary;
using BenchmarkDotNet.Attributes;

namespace Meadowlark.Foundation.Processes.Benchmarks;

/// <summary>A chunked search of memory, measured against a plain loop over the same bytes.</summary>
/// <remarks>
/// Each baseline is the loop one would write first, with no overlap between chunks. No process is read, so this measures
/// only the search, on any machine; choosing a chunk size or a worker count also needs the time a read of the target
/// takes. Compare the ratio to the baseline, not the times.
/// </remarks>
public abstract class ScanBenchmarkBase
{
    /// <summary>Eight mebibytes, so an invocation takes milliseconds.</summary>
    protected const int RegionSize = 8 << 20;

    /// <summary>How far into a structure the child search looks for the address.</summary>
    protected const int ChildSpan = 0x40;

    /// <summary>A plausible heap address, the value the child and pointer searches look for.</summary>
    protected const long Parent = 0x0000020000400100;

    private readonly byte[] _needle = new byte[16];

    protected byte[] Region { get; private set; } = null!; // Set in Setup, which runs before any benchmark.

    protected byte[] Needle => _needle;

    protected HashSet<long> Wanted { get; private set; } = null!; // Set in Setup, which runs before any benchmark.

    protected IReadOnlyList<int> BackOffsets { get; private set; } = null!; // Set in Setup, which runs before any benchmark.

    /// <summary>The region in chunks with no overlap: what the baselines search.</summary>
    protected byte[][] PlainChunks { get; private set; } = null!; // Set in Setup, which runs before any benchmark.

    protected ChunkPlan SequencePlan { get; private set; } = null!; // Set in Setup, which runs before any benchmark.

    protected ChunkPlan ValuePlan { get; private set; } = null!; // Set in Setup, which runs before any benchmark.

    protected ChunkPlan ChildPlan { get; private set; } = null!; // Set in Setup, which runs before any benchmark.

    protected ChunkReader SequenceReader { get; private set; } = null!; // Set in Setup, which runs before any benchmark.

    protected ChunkReader ValueReader { get; private set; } = null!; // Set in Setup, which runs before any benchmark.

    protected ChunkReader ChildReader { get; private set; } = null!; // Set in Setup, which runs before any benchmark.

    /// <summary>The bytes read at once, at two sizes to show how much the search depends on it.</summary>
    [Params(1 << 20, 4 << 20)]
    public int ChunkSize { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        Region = new byte[RegionSize];
        new Random(17).NextBytes(Region);

        for (var index = 0; index < _needle.Length; index++)
        {
            _needle[index] = (byte)(0x40 + index);
        }

        // The needle is at the very end, so the whole region is scanned, as when there is nothing to find.
        _needle.CopyTo(Region, RegionSize - _needle.Length);
        BinaryPrimitives.WriteInt64LittleEndian(Region.AsSpan(RegionSize / 2, sizeof(long)), Parent);

        Wanted = [Parent];
        BackOffsets = ChildSearch.Offsets(ChildSpan);

        SequencePlan = ChunkPlan.ForNeedle(RegionSize, ChunkSize, _needle.Length);
        ValuePlan = ChunkPlan.ForNeedle(RegionSize, ChunkSize, sizeof(long));
        ChildPlan = ChunkPlan.ForSpan(RegionSize, ChunkSize, ChildSpan);

        SequenceReader = Reader(Region);
        ValueReader = Reader(Region);
        ChildReader = Reader(Region);
        PlainChunks = ChunkPlan
            .For(RegionSize, ChunkSize, overlap: 0)
            .Spans
            .Select(span => Region.AsSpan((int)span.Offset, span.Count).ToArray())
            .ToArray();
    }

    /// <summary>A chunk reader over the shared region.</summary>
    /// <remarks>It copies into the caller's buffer, as a read of another process does, so the copy is in the times.</remarks>
    protected static ChunkReader Reader(byte[] region) =>
        (offset, destination) =>
        {
            region.AsSpan((int)offset, destination.Length).CopyTo(destination);
            return true;
        };
}
