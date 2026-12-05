namespace Meadowlark.Starling.Notes.Services;

public interface INoteRepository
{
    Task<Note> AddAsync(string author, string text, DateTimeOffset writtenAt, CancellationToken cancellationToken);

    Task<IReadOnlyList<Note>> ListNewestAsync(string author, int count, CancellationToken cancellationToken);
}
