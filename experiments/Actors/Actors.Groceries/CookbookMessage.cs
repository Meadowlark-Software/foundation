namespace Meadowlark.Foundation.Actors.Groceries;

internal sealed record MealId(Guid Value);

/// <summary>A meal the household makes, and what it needs.</summary>
internal sealed record Meal(MealId Id, string Name, IReadOnlyList<Line> Lines);

/// <summary>Keeps a meal, in place of the one with its ID if there is one.</summary>
internal sealed record SaveMeal(Meal Meal) : IRequest<CookbookView>;

/// <summary>Forgets a meal. Dinners planned from it stay as they are.</summary>
internal sealed record ForgetMeal(MealId Id) : IRequest<CookbookView>;

/// <summary>Asks for the meals once they are not those that the asker has seen, which may take long.</summary>
/// <param name="Seen">Their version, or -1 for none.</param>
internal sealed record WhenCookbookChanges(long Seen) : IRequest<CookbookView>;

[WireProtocol<HouseholdId>("cookbooks")]
internal union CookbookMessage(SaveMeal, ForgetMeal, WhenCookbookChanges);

/// <param name="Version">How many changes there were.</param>
/// <param name="Waiting">Who is told of the next change.</param>
internal sealed record CookbookState(long Version, IReadOnlyList<Meal> Meals, IReadOnlyList<Asker<CookbookView>> Waiting);

internal sealed record CookbookView(long Version, IReadOnlyList<Meal> Meals);
