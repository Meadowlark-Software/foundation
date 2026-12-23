namespace Meadowlark.Foundation.Actors.Groceries;

/// <summary>Someone came home with these things.</summary>
internal sealed record TripFinished(IReadOnlyList<string> Bought);

[EventStream<HouseholdId>("trip-events")]
internal union TripEvent(TripFinished);
