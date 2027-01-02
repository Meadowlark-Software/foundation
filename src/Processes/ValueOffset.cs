namespace Meadowlark.Foundation.Processes;

/// <summary>Represents a 64-bit value found in a region, relative to the region's start.</summary>
/// <param name="Offset">The offset in the region of the value.</param>
/// <param name="Value">The value, one of those searched for.</param>
public readonly record struct ValueOffset(long Offset, long Value);
