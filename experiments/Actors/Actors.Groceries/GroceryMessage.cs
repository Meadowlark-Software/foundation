namespace Meadowlark.Foundation.Actors.Groceries;

/// <summary>Puts a thing on the list by hand, or back on it if it was bought.</summary>
internal sealed record Add(Line Line, string By);

/// <summary>Says whether a thing is in the cart. It says which, and does not turn it over, so that a phone may say it twice.</summary>
internal sealed record Tick(string Name, bool IsBought, string By);

internal sealed record Remove(string Name);

/// <summary>Says where a thing is in the store, for this time and each later one.</summary>
internal sealed record Shelve(string Name, Section Section);

/// <summary>Takes what was bought off the list.</summary>
internal sealed record FinishTrip;

/// <summary>Says all that a dinner needs, in place of what it needed before. It needs nothing once it is off the plan.</summary>
internal sealed record Need(DinnerId Dinner, string Title, IReadOnlyList<Line> Lines);

internal sealed record GetGroceries : IQuestion<GroceryView>;

#pragma warning disable MF0013 // It takes one of these at a time: they are the union's cases, not parameters.
[WireProtocol<HouseholdId>("groceries")]
internal union GroceryMessage(Add, Tick, Remove, Shelve, FinishTrip, Need, GetGroceries);
#pragma warning restore MF0013

/// <param name="Dinner">The dinner it is for, or none if it was put on the list by hand.</param>
/// <param name="For">That dinner's title, or who put it on the list.</param>
internal sealed record Reason(DinnerId? Dinner, string For, string? Amount);

/// <param name="Reasons">Why it is on the list, one or more.</param>
/// <param name="BoughtBy">Who has it in their cart, or none if it is still to be bought.</param>
internal sealed record Item(string Name, Section Section, IReadOnlyList<Reason> Reasons, string? BoughtBy);

/// <summary>Where someone said that a thing is.</summary>
internal sealed record Shelved(string Name, Section Section);

/// <param name="Shelved">Where things are that someone said it of, whether or not they are on the list.</param>
internal sealed record GroceryState(IReadOnlyList<Item> Items, IReadOnlyList<Shelved> Shelved) : IUpgradedFrom<GroceryStateV1, GroceryState>
{
    public static GroceryState From(GroceryStateV1 old) => new(old.Items, old.Shelved);
}

/// <summary>What was kept while the actor itself had to know who followed it.</summary>
internal sealed record GroceryStateV1(long Version, IReadOnlyList<Item> Items, IReadOnlyList<Shelved> Shelved, IReadOnlyList<Asker<GroceryView>> Waiting);

internal sealed record GroceryView(IReadOnlyList<Item> Items);
