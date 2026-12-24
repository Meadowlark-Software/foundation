namespace Meadowlark.Foundation.Actors;

/// <summary>A process's claim to be the node of a name.</summary>
/// <param name="Node">The name.</param>
/// <param name="Run">Which process it is, unlike any other of that name before or after.</param>
/// <param name="Kinds">The kinds it serves, and by which build of their code.</param>
/// <param name="Revision">Which save of the claim this is, or 0 for one not saved yet.</param>
public sealed record NodeClaim(string Node, string Run, IReadOnlyList<KindClaim> Kinds, ulong Revision);
