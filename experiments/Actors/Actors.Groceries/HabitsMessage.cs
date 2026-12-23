namespace Meadowlark.Foundation.Actors.Groceries;

internal sealed record GetHabits : IQuestion<HabitsState>;

[WireProtocol<HouseholdId>("habits")]
internal union HabitsMessage(TripEvent, GetHabits);

/// <param name="Trips">On how many trips it was bought.</param>
/// <param name="LastAt">When the last of those was finished.</param>
internal sealed record Habit(string Name, int Trips, DateTimeOffset LastAt);

internal sealed record HabitsState(IReadOnlyList<Habit> Habits);
