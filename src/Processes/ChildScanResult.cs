namespace Meadowlark.Foundation.Processes;

/// <summary>Represents the result of a scan of one region for child structures.</summary>
/// <param name="Hits">The candidate children, in ascending offset order.</param>
/// <param name="BytesScanned">The number of bytes read and searched, including overlap.</param>
/// <param name="ChunksRead">The number of chunks read successfully.</param>
/// <param name="ChunksUnreadable">The number of chunks that could not be read and were skipped.</param>
public sealed record ChildScanResult(
    IReadOnlyList<ChildOffset> Hits,
    long BytesScanned,
    int ChunksRead,
    int ChunksUnreadable);
