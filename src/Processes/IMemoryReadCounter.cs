namespace Meadowlark.Foundation.Processes;

/// <summary>A memory reader that counts what it asks of the kernel.</summary>
/// <remarks>A capability: a reader that cannot count does not implement it.</remarks>
public interface IMemoryReadCounter
{
    /// <summary>The totals since the reader was opened.</summary>
    MemoryReadCounts Counts { get; }
}

/// <summary>How many reads, region queries and bytes a reader has asked of the kernel.</summary>
/// <param name="Reads">Checked reads, one <c>ReadProcessMemory</c> each, a search's chunks included.</param>
/// <param name="Queries">Region queries, one <c>VirtualQueryEx</c> each, including those a read makes.</param>
/// <param name="Bytes">Bytes the counted reads transferred.</param>
public sealed record MemoryReadCounts(long Reads, long Queries, long Bytes)
{
    /// <summary>What was counted between <paramref name="earlier"/> and this.</summary>
    public MemoryReadCounts Since(MemoryReadCounts earlier)
    {
        return new(Reads - earlier.Reads, Queries - earlier.Queries, Bytes - earlier.Bytes);
    }
}
