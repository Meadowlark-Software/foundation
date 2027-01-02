namespace Meadowlark.Foundation.Processes;

/// <summary>Represents the result of a scan of one region.</summary>
/// <typeparam name="THit">
/// What the scan finds: an offset in the region for a byte sequence, a <see cref="ValueOffset"/>, or a <see cref="ChildOffset"/>.
/// </typeparam>
/// <param name="Hits">What the scan found, in ascending order of offset.</param>
/// <param name="BytesScanned">The number of bytes read and searched, including overlap.</param>
/// <param name="ChunksRead">The number of chunks read successfully.</param>
/// <param name="ChunksUnreadable">The number of chunks that could not be read and were skipped.</param>
/// <remarks>A scan that skipped most of a region and found nothing is not evidence that there is nothing to find.</remarks>
public sealed record ScanResult<THit>(
    IReadOnlyList<THit> Hits,
    long BytesScanned,
    int ChunksRead,
    int ChunksUnreadable);
