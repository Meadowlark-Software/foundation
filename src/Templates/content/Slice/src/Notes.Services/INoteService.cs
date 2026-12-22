using Meadowlark.Foundation.Platform;

namespace Meadowlark.Starling.Notes.Services;

public interface INoteService
{
    Task<WriteNoteOutcome> WriteAsync(string author, NewNote note, CancellationToken cancellationToken);

    // Newest first; null when the request's cursor came from no page of this list.
    Task<Page<Note>?> ListAsync(string author, PageRequest page, CancellationToken cancellationToken);
}
