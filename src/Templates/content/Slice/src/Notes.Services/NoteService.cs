using Meadowlark.Foundation.Platform;

namespace Meadowlark.Starling.Notes.Services;

internal sealed class NoteService : INoteService
{
    public const int MaxLength = 2000;

    private readonly INoteRepository _repository;
    private readonly TimeProvider _time;

    public NoteService(INoteRepository repository, TimeProvider time)
    {
        _repository = repository;
        _time = time;
    }

    public async Task<WriteNoteOutcome> WriteAsync(string author, NewNote note, CancellationToken cancellationToken)
    {
        var text = note.Text.Trim();
        if (text.Length == 0)
        {
            return new WriteNoteOutcome.Refused("required");
        }

        if (text.Length > MaxLength)
        {
            return new WriteNoteOutcome.Refused("tooLong");
        }

        return new WriteNoteOutcome.Written(await _repository.AddAsync(author, text, _time.GetUtcNow(), cancellationToken));
    }

    public Task<Page<Note>?> ListAsync(string author, PageRequest page, CancellationToken cancellationToken) =>
        _repository.ListNewestAsync(author, page, cancellationToken);
}
