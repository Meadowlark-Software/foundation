namespace Meadowlark.Starling.Notes.Persistence;

internal sealed class NoteRow
{
    public long Id { get; set; }

    public required string Author { get; set; }

    public required string Text { get; set; }

    public DateTimeOffset WrittenAt { get; set; }

    public Note ToNote() => new() { Id = Id, Text = Text, WrittenAt = WrittenAt };
}
