using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Starling.Notes.Persistence;

/// <summary>The notes slice's tables, in the <c>notes</c> schema.</summary>
internal sealed class NotesContext : DbContext
{
    /// <summary>The schema holding the slice's tables and its migrations history.</summary>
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
