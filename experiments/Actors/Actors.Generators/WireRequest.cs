namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>A request of a wire protocol, and how its reply is written.</summary>
/// <param name="Type">The request's fully qualified name.</param>
/// <param name="Reply">The reply's.</param>
/// <param name="Wire">The expression for the reply's codec.</param>
internal sealed record WireRequest(string Type, string Reply, string Wire);
