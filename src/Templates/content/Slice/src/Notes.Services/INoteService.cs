namespace Meadowlark.Starling.Notes.Services;

/// <summary>Writes and reads each person's notes.</summary>
public interface INoteService
{
    /// <summary>Writes the note for <paramref name="author"/>, or refuses it, naming why.</summary>
    Task<WriteNoteOutcome> WriteAsync(string author, NewNote note, CancellationToken cancellationToken);

    /// <summary>The newest of <paramref name="author"/>'s notes, newest first, at most <see cref="NoteService.MostListed"/>.</summary>
    Task<IReadOnlyList<Note>> ListAsync(string author, CancellationToken cancellationToken);
}
