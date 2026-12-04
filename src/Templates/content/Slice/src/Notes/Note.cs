namespace Meadowlark.Starling.Notes;

/// <summary>One of someone's notes, as the API answers it.</summary>
public sealed record Note
{
    /// <summary>Its number, unique across every note.</summary>
    public required long Id { get; init; }

    /// <summary>What it says, without leading or trailing white space.</summary>
    public required string Text { get; init; }

    /// <summary>When it was written, in UTC.</summary>
    public required DateTimeOffset WrittenAt { get; init; }
}
