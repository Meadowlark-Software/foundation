namespace Meadowlark.Starling.Notes.Services;

/// <summary>Where notes are kept.</summary>
public interface INoteRepository
{
    /// <summary>Keeps the note, giving it its number.</summary>
    Task<Note> AddAsync(string author, string text, DateTimeOffset writtenAt, CancellationToken cancellationToken);

    /// <summary>The newest <paramref name="count"/> of <paramref name="author"/>'s notes, newest first.</summary>
    Task<IReadOnlyList<Note>> ListNewestAsync(string author, int count, CancellationToken cancellationToken);
}
