namespace Meadowlark.Foundation.Actors;

/// <summary>A node's claim to serve a kind.</summary>
/// <param name="Kind">The kind.</param>
/// <param name="Build">Which build of the kind's code it runs, the same for each node that runs that one.</param>
/// <param name="Generation">How many builds the nodes had seen by this one. Only nodes with the highest have actors of the kind.</param>
public sealed record KindClaim(string Kind, string Build, long Generation);
