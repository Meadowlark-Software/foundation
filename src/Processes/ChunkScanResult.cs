namespace Meadowlark.Foundation.Processes;

/// <summary>What a scan found, and how much of the region it read to find it.</summary>
/// <param name="Offsets">The region-relative offsets of the matches, in ascending order.</param>
/// <param name="BytesScanned">How many bytes were read and searched, overlap included.</param>
/// <param name="ChunksRead">How many chunks were read successfully.</param>
/// <param name="ChunksUnreadable">How many chunks could not be read and were skipped.</param>
/// <remarks>A search that skipped most of a region and found nothing is not evidence of absence.</remarks>
public sealed record ChunkScanResult(
    IReadOnlyList<long> Offsets,
    long BytesScanned,
    int ChunksRead,
    int ChunksUnreadable);
