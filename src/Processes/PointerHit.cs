namespace Meadowlark.Foundation.Processes;

/// <summary>Represents a pointer found by a pointer search.</summary>
/// <param name="Where">The address of the pointer.</param>
/// <param name="Target">The pointer's value, one of the values searched for.</param>
public sealed record PointerHit(nint Where, nint Target);
