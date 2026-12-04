namespace Meadowlark.Starling.Notes.Services;

/// <summary>Checks each note before it is kept, and stamps it with the time.</summary>
internal sealed class NoteService : INoteService
{
    /// <summary>The most characters each note may hold.</summary>
    public const int MaxLength = 2000;

    /// <summary>The most notes a list holds.</summary>
    public const int MostListed = 100;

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

    public Task<IReadOnlyList<Note>> ListAsync(string author, CancellationToken cancellationToken) =>
        _repository.ListNewestAsync(author, MostListed, cancellationToken);
}
