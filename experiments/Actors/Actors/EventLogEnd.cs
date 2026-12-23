namespace Meadowlark.Foundation.Actors;

/// <summary>Represents where a stream ends.</summary>
/// <param name="Log">Which log it is, unlike any other of the same name before or after, as each numbers its events from 1.</param>
/// <param name="Last">The last event's number, or 0 if there was none.</param>
public sealed record EventLogEnd(string Log, ulong Last);
