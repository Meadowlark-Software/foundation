namespace Meadowlark.Foundation.Processes;

/// <summary>Represents what one search worker read and found.</summary>
/// <typeparam name="THit">The type of hit.</typeparam>
/// <param name="Hits">The worker's hits, in ascending order.</param>
/// <param name="BytesScanned">The number of bytes the worker read and searched.</param>
/// <param name="ChunksUnreadable">The number of chunks the worker could not read and skipped.</param>
internal readonly record struct ScanRunPart<THit>(List<THit> Hits, long BytesScanned, int ChunksUnreadable);
