namespace Meadowlark.Starling.Notes;

public sealed record Note
{
    public required long Id { get; init; }

    public required string Text { get; init; }

    public required DateTimeOffset WrittenAt { get; init; }
}
