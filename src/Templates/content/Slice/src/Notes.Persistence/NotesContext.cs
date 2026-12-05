using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Starling.Notes.Persistence;

internal sealed class NotesContext : DbContext
{
    public const string Schema = "notes";

    public NotesContext(DbContextOptions<NotesContext> options)
        : base(options)
    {
    }

    public DbSet<NoteRow> Notes => Set<NoteRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<NoteRow>(note =>
        {
            note.Property(row => row.Author).HasMaxLength(200);
            note.Property(row => row.Text).HasMaxLength(2000);

            // Lists read one author's notes newest first, straight from this index.
            note.HasIndex(row => new { row.Author, row.WrittenAt, row.Id }).IsDescending(false, true, true);
        });
    }
}
