namespace Meadowlark.Foundation.Actors.Groceries;

internal sealed record HouseholdId(string Name)
{
    /// <summary>Gets the one household that an app is for.</summary>
    /// <remarks>Static: it cannot change.</remarks>
    public static HouseholdId Home { get; } = new("home");
}
