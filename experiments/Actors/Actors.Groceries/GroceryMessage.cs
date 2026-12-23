namespace Meadowlark.Foundation.Actors.Groceries;

/// <summary>Puts a thing on the list by hand, or back on it if it was bought.</summary>
internal sealed record Add(Line Line, string By) : IRequest<GroceryView>;

/// <summary>Says whether a thing is in the cart. It says which, and does not turn it over, so that a phone may say it twice.</summary>
internal sealed record Tick(string Name, bool IsBought, string By) : IRequest<GroceryView>;

internal sealed record Remove(string Name) : IRequest<GroceryView>;

/// <summary>Says where a thing is in the store, for this time and each later one.</summary>
internal sealed record Shelve(string Name, Section Section) : IRequest<GroceryView>;

/// <summary>Takes what was bought off the list.</summary>
internal sealed record FinishTrip : IRequest<GroceryView>;

/// <summary>Asks for the list once it is not the one that the asker has seen, which may take long.</summary>
/// <param name="Seen">Its version, or -1 for none.</param>
internal sealed record WhenGroceriesChange(long Seen) : IRequest<GroceryView>;

/// <summary>Says all that a dinner needs, in place of what it needed before. It needs nothing once it is off the plan.</summary>
internal sealed record Need(DinnerId Dinner, string Title, IReadOnlyList<Line> Lines);

#pragma warning disable MF0013 // It takes one of these at a time: they are the union's cases, not parameters.
[WireProtocol<HouseholdId>("groceries")]
internal union GroceryMessage(Add, Tick, Remove, Shelve, FinishTrip, WhenGroceriesChange, Need);
#pragma warning restore MF0013

/// <param name="Dinner">The dinner it is for, or none if it was put on the list by hand.</param>
/// <param name="For">That dinner's title, or who put it on the list.</param>
internal sealed record Reason(DinnerId? Dinner, string For, string? Amount);

/// <param name="Reasons">Why it is on the list, one or more.</param>
/// <param name="BoughtBy">Who has it in their cart, or none if it is still to be bought.</param>
internal sealed record Item(string Name, Section Section, IReadOnlyList<Reason> Reasons, string? BoughtBy);

/// <summary>Where someone said that a thing is.</summary>
internal sealed record Shelved(string Name, Section Section);

/// <param name="Version">How many changes there were, so that one who has seen the list can tell whether it is another.</param>
/// <param name="Waiting">Who is told of the next change.</param>
internal sealed record GroceryState(long Version, IReadOnlyList<Item> Items, IReadOnlyList<Shelved> Shelved, IReadOnlyList<Asker<GroceryView>> Waiting);

internal sealed record GroceryView(long Version, IReadOnlyList<Item> Items);
