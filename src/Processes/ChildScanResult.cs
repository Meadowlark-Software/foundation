namespace Meadowlark.Foundation.Processes;

/// <summary>What a child scan found, and how much of the region it read to find it.</summary>
/// <param name="Hits">The candidate children, in ascending offset order.</param>
/// <param name="BytesScanned">How many bytes were read and searched, overlap included.</param>
/// <param name="ChunksRead">How many chunks were read successfully.</param>
/// <param name="ChunksUnreadable">How many chunks could not be read and were skipped.</param>
public sealed record ChildScanResult(
    IReadOnlyList<ChildOffset> Hits,
    long BytesScanned,
    int ChunksRead,
    int ChunksUnreadable);
