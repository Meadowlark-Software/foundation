namespace Meadowlark.Starling.Notes;

/// <summary>The note to write, as the client sends it.</summary>
public sealed record NewNote
{
    /// <summary>What it says; leading and trailing white space is dropped.</summary>
    public required string Text { get; init; }
}
