using Meadowlark.Starling.Notes.Services;
using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Starling.Notes.Persistence;

/// <summary>Keeps notes in Postgres through <see cref="NotesContext"/>.</summary>
internal sealed class EfNoteRepository : INoteRepository
{
    private readonly NotesContext _context;

    public EfNoteRepository(NotesContext context)
    {
        _context = context;
    }

    public async Task<Note> AddAsync(string author, string text, DateTimeOffset writtenAt, CancellationToken cancellationToken)
    {
        var row = new NoteRow { Author = author, Text = text, WrittenAt = writtenAt };
        _context.Notes.Add(row);
        await _context.SaveChangesAsync(cancellationToken);
        return row.ToNote();
    }

    public async Task<IReadOnlyList<Note>> ListNewestAsync(string author, int count, CancellationToken cancellationToken) =>
        await _context.Notes
            .Where(row => row.Author == author)
            .OrderByDescending(row => row.WrittenAt)
            .ThenByDescending(row => row.Id)
            .Take(count)
            .Select(row => new Note { Id = row.Id, Text = row.Text, WrittenAt = row.WrittenAt })
            .ToListAsync(cancellationToken);
}
