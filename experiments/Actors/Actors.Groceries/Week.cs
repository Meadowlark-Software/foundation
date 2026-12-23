namespace Meadowlark.Foundation.Actors.Groceries;

/// <summary>Represents the dinners of one week, and has the grocery list hold what they need.</summary>
internal sealed partial class Week : ISavedActor<WeekMessage, WeekState>
{
    public WeekState State { get; private set; } = new([]);

    private void Handle(Plan plan, ISavedContext<WeekMessage> context)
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
        State = new WeekState([.. State.Dinners.Where(each => each.Day != plan.Day), dinner]);
    }

    private void Handle(Unplan unplan, ISavedContext<WeekMessage> context)
    {
        if (On(unplan.Day) is { } dinner)
        {
            Need(dinner with { Lines = [] }, context);
            State = new WeekState([.. State.Dinners.Where(each => each != dinner)]);
        }
    }

    // The list goes by the dinner, not the day, so it need not hear of this.
    private void Handle(Move move)
    {
        if (State.Dinners.FirstOrDefault(each => each.Id == move.Dinner) is { } dinner && dinner.Day != move.To)
        {
            State = new WeekState([.. State.Dinners.Select(each => each == dinner ? each with { Day = move.To } : each.Day == move.To ? each with { Day = dinner.Day } : each)]);
        }
    }

    private WeekState Handle(GetWeek question) => State;

    private Dinner? On(DayOfWeek day) => State.Dinners.FirstOrDefault(each => each.Day == day);

    private static void Need(Dinner dinner, ISavedContext context) =>
        context.To(GroceryMessage.Kind, HouseholdId.Home).Need(dinner.Id, dinner.Title, dinner.Lines);
}
