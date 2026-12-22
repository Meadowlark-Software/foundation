using Meadowlark.Foundation.Persistence.Postgres.Paging;
using Meadowlark.Foundation.Platform;
using Meadowlark.Starling.Notes.Services;
using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Starling.Notes.Persistence;

internal sealed class EfNoteRepository : INoteRepository
{
    // The order of the index in NotesContext, so each page is read straight from it.
    private static readonly KeysetOrder<NoteRow, DateTimeOffset, long> Newest = new(row => row.WrittenAt, row => row.Id, Descending: true);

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

    public async Task<Page<Note>?> ListNewestAsync(string author, PageRequest page, CancellationToken cancellationToken)
    {
        var rows = await _context.Notes
            .AsNoTracking()
            .Where(row => row.Author == author)
            .ToPageAsync(Newest, page, cancellationToken);
        return rows?.Select(row => row.ToNote());
    }
}
