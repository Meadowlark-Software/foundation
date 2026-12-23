namespace Meadowlark.Foundation.Actors.Groceries;

/// <param name="Text">What a person typed, such as "2 lb ground beef".</param>
internal sealed record AddRequest(string Text, string By);

internal sealed record TickRequest(string Name, bool IsBought, string By);

internal sealed record RemoveRequest(string Name);

internal sealed record ShelveRequest(string Name, Section Section);

/// <param name="Lines">What it needs, each as a person typed it.</param>
internal sealed record PlanRequest(string Title, IReadOnlyList<string> Lines);

internal sealed record MoveRequest(Guid Dinner, DayOfWeek To);

/// <param name="Lines">What it needs, each as a person typed it.</param>
internal sealed record MealRequest(string Name, IReadOnlyList<string> Lines);
