namespace Meadowlark.Foundation.Processes;

/// <summary>What one worker read and found, in the counts every search result carries.</summary>
/// <param name="Hits">What that worker found, ascending in itself.</param>
/// <param name="BytesScanned">How many bytes it read and searched.</param>
/// <param name="ChunksUnreadable">How many chunks it could not read and skipped.</param>
public readonly record struct ScanRunPart<THit>(List<THit> Hits, long BytesScanned, int ChunksUnreadable);
