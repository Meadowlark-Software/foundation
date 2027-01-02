namespace Meadowlark.Foundation.Processes;

/// <summary>Represents a candidate child structure that holds a pointer to its parent.</summary>
/// <param name="Child">The address where the child starts.</param>
/// <param name="BackOffset">The offset from <paramref name="Child"/> of the pointer to the parent.</param>
public sealed record ChildHit(nint Child, int BackOffset);
