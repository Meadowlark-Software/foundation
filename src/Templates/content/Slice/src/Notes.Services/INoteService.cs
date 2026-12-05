namespace Meadowlark.Starling.Notes.Services;

public interface INoteService
{
    Task<WriteNoteOutcome> WriteAsync(string author, NewNote note, CancellationToken cancellationToken);

    Task<IReadOnlyList<Note>> ListAsync(string author, CancellationToken cancellationToken);
}
