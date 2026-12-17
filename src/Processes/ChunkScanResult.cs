namespace Meadowlark.Foundation.Processes;

/// <summary>Represents the result of a scan of one region for a byte sequence.</summary>
/// <param name="Offsets">The offsets of the matches in the region, in ascending order.</param>
/// <param name="BytesScanned">The number of bytes read and searched, including overlap.</param>
/// <param name="ChunksRead">The number of chunks read successfully.</param>
/// <param name="ChunksUnreadable">The number of chunks that could not be read and were skipped.</param>
/// <remarks>A scan that skipped most of a region and found nothing is not evidence that the bytes are absent.</remarks>
public sealed record ChunkScanResult(
    IReadOnlyList<long> Offsets,
    long BytesScanned,
    int ChunksRead,
    int ChunksUnreadable);
