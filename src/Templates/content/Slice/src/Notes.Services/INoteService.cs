using Meadowlark.Foundation.Platform;

namespace Meadowlark.Starling.Notes.Services;

public interface INoteService
{
    Task<WriteNoteOutcome> WriteAsync(string author, NewNote note, CancellationToken cancellationToken);

    // Lists the newest first. Returns null when the request's cursor did not come from a page of this list.
    Task<Page<Note>?> ListAsync(string author, PageRequest page, CancellationToken cancellationToken);
}
