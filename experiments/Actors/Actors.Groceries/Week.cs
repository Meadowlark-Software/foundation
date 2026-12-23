namespace Meadowlark.Foundation.Actors.Groceries;

/// <summary>Represents the dinners of one week, and has the grocery list hold what they need.</summary>
internal sealed partial class Week : IActor<WeekMessage>, IStateful<WeekState>
{
    private readonly IActorNode _node;

    public Week(IActorNode node)
    {
        _node = node;
    }

    public WeekState State { get; private set; } = new(Version: 0, Dinners: [], Waiting: []);

    private WeekView View => new(State.Version, State.Dinners);

    private void Handle(WhenWeekChanges request, Asker<WeekView> asker, IActorContext<WeekMessage> context)
    {
        if (request.Seen != State.Version)
        {
            context.Reply(asker, View);
            return;
        }

        State = State with { Waiting = Waiters.With(State.Waiting, asker, View, context) };
    }

    private WeekView Handle(Plan plan, IActorContext<WeekMessage> context)
    {
        // The same meal with other lines is still the same dinner, so what is already in the cart for it counts.
        var before = On(plan.Day);
        var isSame = before?.Title == plan.Title;
        if (before is not null && !isSame)
        {
            Need(before with { Lines = [] }, context);
        }

        var dinner = new Dinner(Id: isSame ? before!.Id : new DinnerId(Guid.NewGuid()), Day: plan.Day, Title: plan.Title, Lines: plan.Lines); // Not null, as it has the same title.
        Need(dinner, context);
        return Change([.. State.Dinners.Where(each => each.Day != plan.Day), dinner], context);
    }

    private WeekView Handle(Unplan unplan, IActorContext<WeekMessage> context)
    {
        if (On(unplan.Day) is not { } dinner)
        {
            return View;
        }

        Need(dinner with { Lines = [] }, context);
        return Change([.. State.Dinners.Where(each => each != dinner)], context);
    }

    // The list goes by the dinner, not the day, so it need not hear of this.
    private WeekView Handle(Move move, IActorContext<WeekMessage> context) =>
        State.Dinners.FirstOrDefault(each => each.Id == move.Dinner) is { } dinner && dinner.Day != move.To
            ? Change([.. State.Dinners.Select(each => each == dinner ? each with { Day = move.To } : each.Day == move.To ? each with { Day = dinner.Day } : each)], context)
            : View;

    private Dinner? On(DayOfWeek day) => State.Dinners.FirstOrDefault(each => each.Day == day);

    private void Need(Dinner dinner, IActorContext<WeekMessage> context) =>
        context.Send(_node.Get(GroceryMessage.Kind, HouseholdId.Home), new Need(dinner.Id, dinner.Title, dinner.Lines));

    private WeekView Change(IReadOnlyList<Dinner> dinners, IActorContext<WeekMessage> context)
    {
        var waiting = State.Waiting;
        State = State with { Version = State.Version + 1, Dinners = dinners, Waiting = [] };
        Waiters.Tell(waiting, View, context);
        return View;
    }
}
