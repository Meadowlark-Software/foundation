namespace Meadowlark.Foundation.Actors.Groceries;

/// <summary>Represents the meals a household knows how to make.</summary>
internal sealed partial class Cookbook : IActor<CookbookMessage>, IStateful<CookbookState>
{
    public CookbookState State { get; private set; } = new(Version: 0, Meals: [], Waiting: []);

    private CookbookView View => new(State.Version, State.Meals);

    private void Handle(WhenCookbookChanges request, Asker<CookbookView> asker, IActorContext<CookbookMessage> context)
    {
        if (request.Seen != State.Version)
        {
            context.Reply(asker, View);
            return;
        }

        State = State with { Waiting = Waiters.With(State.Waiting, asker, View, context) };
    }

    private CookbookView Handle(SaveMeal save, IActorContext<CookbookMessage> context) =>
        Change([.. State.Meals.Where(each => each.Id != save.Meal.Id), save.Meal], context);

    private CookbookView Handle(ForgetMeal forget, IActorContext<CookbookMessage> context) =>
        Change([.. State.Meals.Where(each => each.Id != forget.Id)], context);

    private CookbookView Change(IReadOnlyList<Meal> meals, IActorContext<CookbookMessage> context)
    {
        var waiting = State.Waiting;
        State = State with { Version = State.Version + 1, Meals = meals, Waiting = [] };
        Waiters.Tell(waiting, View, context);
        return View;
    }
}
