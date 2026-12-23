namespace Meadowlark.Foundation.Actors.Groceries;

/// <summary>A week, by the date of its Monday, such as "2026-12-21".</summary>
internal sealed record WeekId(string Monday);

internal sealed record DinnerId(Guid Value);

/// <summary>Plans what to eat on a day, in place of what was planned. A dinner that needs nothing, such as leftovers, has no lines.</summary>
internal sealed record Plan(DayOfWeek Day, string Title, IReadOnlyList<Line> Lines);

internal sealed record Unplan(DayOfWeek Day);

/// <summary>Moves a dinner to another day, whose own dinner takes its place. Said twice, it changes nothing more.</summary>
internal sealed record Move(DinnerId Dinner, DayOfWeek To);

internal sealed record GetWeek : IQuestion<WeekState>;

[WireProtocol<WeekId>("weeks")]
internal union WeekMessage(Plan, Unplan, Move, GetWeek);

/// <param name="Lines">What it needs, which stays as it was if the meal in the cookbook changes later.</param>
internal sealed record Dinner(DinnerId Id, DayOfWeek Day, string Title, IReadOnlyList<Line> Lines);

internal sealed record WeekState(IReadOnlyList<Dinner> Dinners) : IUpgradedFrom<WeekStateV1, WeekState>
{
    public static WeekState From(WeekStateV1 old) => new(old.Dinners);
}

/// <summary>What was kept while the actor itself had to know who followed it.</summary>
internal sealed record WeekStateV1(long Version, IReadOnlyList<Dinner> Dinners, IReadOnlyList<Asker<WeekState>> Waiting);
