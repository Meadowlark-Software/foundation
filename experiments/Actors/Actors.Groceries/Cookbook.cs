namespace Meadowlark.Foundation.Actors.Groceries;

/// <summary>Represents the meals a household knows how to make.</summary>
internal sealed partial class Cookbook : ISavedActor<CookbookMessage, CookbookState>
{
    public CookbookState State { get; private set; } = new([]);

    private void Handle(SaveMeal save) => State = new CookbookState([.. State.Meals.Where(each => each.Id != save.Meal.Id), save.Meal]);

    private void Handle(ForgetMeal forget) => State = new CookbookState([.. State.Meals.Where(each => each.Id != forget.Id)]);

    private CookbookState Handle(GetCookbook question) => State;
}
