namespace Meadowlark.Foundation.Actors.Groceries;

internal sealed record GetHabits : IQuestion<HabitsState>;

[Projection<HouseholdId>("habits")]
internal union HabitsMessage(GetHabits);

/// <param name="Trips">On how many trips it was bought.</param>
/// <param name="LastAt">When the last of those was finished.</param>
internal sealed record Habit(string Name, int Trips, DateTimeOffset LastAt);

internal sealed record HabitsState(IReadOnlyList<Habit> Habits);
