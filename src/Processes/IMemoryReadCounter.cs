namespace Meadowlark.Foundation.Processes;

/// <summary>Defines a memory reader that counts the requests it makes of the operating system.</summary>
/// <remarks>A reader that cannot count does not implement this interface.</remarks>
public interface IMemoryReadCounter
{
    /// <summary>Gets the totals since the reader was opened.</summary>
    MemoryReadCounts Counts { get; }
}

/// <summary>Represents the number of reads, region queries, and bytes a memory reader has requested.</summary>
/// <param name="Reads">The number of reads, one <c>ReadProcessMemory</c> call each, including a search's chunks.</param>
/// <param name="Queries">The number of region queries, one <c>VirtualQueryEx</c> call each, including those that explain why a read failed.</param>
/// <param name="Bytes">The number of bytes the counted reads transferred.</param>
public sealed record MemoryReadCounts(long Reads, long Queries, long Bytes)
{
    /// <summary>Subtracts earlier counts from these.</summary>
    /// <param name="earlier">The counts taken earlier.</param>
    /// <returns>The counts between <paramref name="earlier"/> and these.</returns>
    public MemoryReadCounts Since(MemoryReadCounts earlier)
    {
        return new(Reads - earlier.Reads, Queries - earlier.Queries, Bytes - earlier.Bytes);
    }
}
