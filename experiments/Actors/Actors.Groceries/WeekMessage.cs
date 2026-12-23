namespace Meadowlark.Foundation.Actors.Groceries;

/// <summary>A week, by the date of its Monday, such as "2026-12-21".</summary>
internal sealed record WeekId(string Monday);

internal sealed record DinnerId(Guid Value);

/// <summary>Plans what to eat on a day, in place of what was planned. A dinner that needs nothing, such as leftovers, has no lines.</summary>
internal sealed record Plan(DayOfWeek Day, string Title, IReadOnlyList<Line> Lines) : IRequest<WeekView>;

internal sealed record Unplan(DayOfWeek Day) : IRequest<WeekView>;

/// <summary>Moves a dinner to another day, whose own dinner takes its place. Said twice, it changes nothing more.</summary>
internal sealed record Move(DinnerId Dinner, DayOfWeek To) : IRequest<WeekView>;

/// <summary>Asks for the plan once it is not the one that the asker has seen, which may take long.</summary>
/// <param name="Seen">Its version, or -1 for none.</param>
internal sealed record WhenWeekChanges(long Seen) : IRequest<WeekView>;

[WireProtocol<WeekId>("weeks")]
internal union WeekMessage(Plan, Unplan, Move, WhenWeekChanges);

/// <param name="Lines">What it needs, which stays as it was if the meal in the cookbook changes later.</param>
internal sealed record Dinner(DinnerId Id, DayOfWeek Day, string Title, IReadOnlyList<Line> Lines);

/// <param name="Version">How many changes there were.</param>
/// <param name="Waiting">Who is told of the next change.</param>
internal sealed record WeekState(long Version, IReadOnlyList<Dinner> Dinners, IReadOnlyList<Asker<WeekView>> Waiting);

internal sealed record WeekView(long Version, IReadOnlyList<Dinner> Dinners);
