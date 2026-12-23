namespace Meadowlark.Foundation.Actors.Groceries;

/// <summary>What a household buys time and again, worked out from its trips, to offer when the list is written.</summary>
internal sealed partial class Habits : IActor<HabitsMessage>, IStateful<HabitsState>, IProjection<TripEvent, HouseholdId>
{
    public HabitsState State { get; private set; } = new([]);

    public static IEnumerable<HouseholdId> KeysOf(TripEvent given, EventInfo<HouseholdId> info) => [info.Key];

    private void Handle(TripEvent given, EventInfo<HouseholdId> info) => State = given switch
    {
        TripFinished trip => new HabitsState(trip.Bought.Aggregate(State.Habits, (habits, name) => With(habits, name, info.PublishedAt))),
    };

    private HabitsState Handle(GetHabits request) => State;

    private static IReadOnlyList<Habit> With(IReadOnlyList<Habit> habits, string name, DateTimeOffset at)
    {
        var before = habits.FirstOrDefault(each => Line.IsSame(each.Name, name));
        return [.. habits.Where(each => each != before), new Habit(name, (before?.Trips ?? 0) + 1, at)];
    }
}
