using Meadowlark.Foundation.Platform;

namespace Meadowlark.Starling.Notes.Services;

public interface INoteRepository
{
    Task<Note> AddAsync(string author, string text, DateTimeOffset writtenAt, CancellationToken cancellationToken);

    // Null when the request's cursor came from no page of this list.
    Task<Page<Note>?> ListNewestAsync(string author, PageRequest page, CancellationToken cancellationToken);
}
