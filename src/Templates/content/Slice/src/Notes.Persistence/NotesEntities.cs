namespace Meadowlark.Starling.Notes.Persistence;

/// <summary>A row of the <c>notes</c> table.</summary>
internal sealed class NoteRow
{
    public long Id { get; set; }

    public required string Author { get; set; }

    public required string Text { get; set; }

    public DateTimeOffset WrittenAt { get; set; }

    public Note ToNote() => new() { Id = Id, Text = Text, WrittenAt = WrittenAt };
}
