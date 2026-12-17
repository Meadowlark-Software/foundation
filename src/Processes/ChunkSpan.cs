namespace Meadowlark.Foundation.Processes;

/// <summary>Represents one chunk of a region.</summary>
/// <param name="Offset">The offset in the region where the chunk starts.</param>
/// <param name="Count">The number of bytes in the chunk.</param>
public readonly record struct ChunkSpan(long Offset, int Count);
