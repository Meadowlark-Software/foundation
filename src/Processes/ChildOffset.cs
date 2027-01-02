namespace Meadowlark.Foundation.Processes;

/// <summary>Represents a candidate child structure found in a region, relative to the region's start.</summary>
/// <param name="Start">The offset in the region where the child starts.</param>
/// <param name="BackOffset">The offset from the child's start of the pointer to the parent.</param>
public readonly record struct ChildOffset(long Start, int BackOffset);
