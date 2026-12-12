namespace Meadowlark.Foundation.Processes;

/// <summary>One chunk of a region: where it starts and how many bytes were read for it.</summary>
/// <param name="Offset">How far the chunk starts into its region.</param>
/// <param name="Count">How many bytes the chunk holds.</param>
public readonly record struct ChunkSpan(long Offset, int Count);
