namespace Meadowlark.Foundation.Actors.Groceries;

/// <param name="Amounts">How much of it was wanted, as it was written, for each that said so.</param>
/// <param name="By">Who had it in their cart.</param>
internal sealed record Purchase(string Name, IReadOnlyList<string> Amounts, string By);

/// <summary>Someone came home with these things.</summary>
internal sealed record TripFinished(IReadOnlyList<Purchase> Bought);

[EventStream<HouseholdId>("trip-events")]
internal union TripEvent(TripFinished);
