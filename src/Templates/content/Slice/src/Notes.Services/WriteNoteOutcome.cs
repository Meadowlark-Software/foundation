namespace Meadowlark.Starling.Notes.Services;

public closed record WriteNoteOutcome
{
    public sealed record Written(Note Note) : WriteNoteOutcome;

    // Code is `required` or `tooLong`; the client words the message.
    public sealed record Refused(string Code) : WriteNoteOutcome;
}
