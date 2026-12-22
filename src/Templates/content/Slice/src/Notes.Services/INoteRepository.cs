using Meadowlark.Foundation.Platform;

namespace Meadowlark.Starling.Notes.Services;

public interface INoteRepository
{
    Task<Note> AddAsync(string author, string text, DateTimeOffset writtenAt, CancellationToken cancellationToken);

    // Returns null when the request's cursor did not come from a page of this list.
    Task<Page<Note>?> ListNewestAsync(string author, PageRequest page, CancellationToken cancellationToken);
}
