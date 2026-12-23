namespace Meadowlark.Foundation.Actors.Groceries;

internal sealed record MealId(Guid Value);

/// <summary>A meal the household makes, and what it needs.</summary>
internal sealed record Meal(MealId Id, string Name, IReadOnlyList<Line> Lines);

/// <summary>Keeps a meal, in place of the one with its ID if there is one.</summary>
internal sealed record SaveMeal(Meal Meal);

/// <summary>Forgets a meal. Dinners planned from it stay as they are.</summary>
internal sealed record ForgetMeal(MealId Id);

internal sealed record GetCookbook : IQuestion<CookbookState>;

[WireProtocol<HouseholdId>("cookbooks")]
internal union CookbookMessage(SaveMeal, ForgetMeal, GetCookbook);

internal sealed record CookbookState(IReadOnlyList<Meal> Meals) : IUpgradedFrom<CookbookStateV1, CookbookState>
{
    public static CookbookState From(CookbookStateV1 old) => new(old.Meals);
}

/// <summary>What was kept while the actor itself had to know who followed it.</summary>
internal sealed record CookbookStateV1(long Version, IReadOnlyList<Meal> Meals, IReadOnlyList<Asker<CookbookState>> Waiting);
