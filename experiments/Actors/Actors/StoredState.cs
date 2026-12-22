namespace Meadowlark.Foundation.Actors;

/// <summary>An actor's state as it is kept.</summary>
/// <param name="Json">The state.</param>
/// <param name="Revision">Which save this is, which the next must name; never 0.</param>
public sealed record StoredState(byte[] Json, ulong Revision);
