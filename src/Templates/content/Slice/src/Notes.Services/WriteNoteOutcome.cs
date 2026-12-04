namespace Meadowlark.Starling.Notes.Services;

/// <summary>What became of the note someone asked to write.</summary>
public closed record WriteNoteOutcome
{
    /// <summary>The note was written.</summary>
    public sealed record Written(Note Note) : WriteNoteOutcome;

    /// <summary>
    /// The note was refused, for a reason the client words in its own message: <c>required</c> when it says nothing,
    /// <c>tooLong</c> when it says more than <see cref="NoteService.MaxLength"/> characters.
    /// </summary>
    public sealed record Refused(string Code) : WriteNoteOutcome;
}
