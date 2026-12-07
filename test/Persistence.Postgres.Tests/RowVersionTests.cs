using Meadowlark.Foundation.Persistence.Postgres.Concurrency;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class RowVersionTests : ContextHostTests<NotebookContext>
{
    private static readonly PostgresContext Notebook = new() { ConnectionStringName = TestHosts.OrdersConnection };

    public RowVersionTests(PostgresServer server)
        : base(server, Notebook)
    {
    }

    [Fact]
    public async Task AnEditToTheVersionStillStoredIsSavedAndMovesTheVersionOn()
    {
        var seen = await ReadAsync();

        var saved = await EditAsync(seen.Version, "second");

        Assert.True(saved);
        var now = await ReadAsync();
        Assert.Equal("second", now.Text);
        Assert.NotEqual(seen.Version, now.Version);
    }

    [Fact]
    public async Task AnEditToAVersionSomeoneElseChangedIsRefusedAndNothingIsSaved()
    {
        var seen = await ReadAsync();
        Assert.True(await EditAsync(seen.Version, "theirs"));

        var saved = await EditAsync(seen.Version, "mine");

        Assert.False(saved);
        Assert.Equal("theirs", (await ReadAsync()).Text);
    }

    [Fact]
    public async Task ADeleteOfAChangedVersionIsRefused()
    {
        var seen = await ReadAsync();
        Assert.True(await EditAsync(seen.Version, "theirs"));

        var deleted = await InNotebook(async context =>
        {
            var note = await context.Notes.SingleAsync(Token);
            context.ExpectVersion(note, seen.Version);
            context.Notes.Remove(note);
            return await context.SaveUnlessChangedAsync(Token);
        });

        Assert.False(deleted);
        Assert.Equal(1, await InNotebook(context => context.Notes.CountAsync(Token)));
    }

    [Fact]
    public async Task NoMigrationAddsTheVersionColumn()
    {
        var script = await InNotebook(context => Task.FromResult(context.Database.GenerateCreateScript()));

        Assert.DoesNotContain("xmin", script, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATypeWithoutARowVersionCannotExpectOne()
    {
        var thrown = await InNotebook(context => Task.FromResult(Assert.Throws<InvalidOperationException>(
            () => context.ExpectVersion(new Label { Name = "work" }, 1))));

        Assert.Contains("Label has no row version", thrown.Message, StringComparison.Ordinal);
    }

    protected override async Task PrepareAsync(NotebookContext context, CancellationToken cancellationToken)
    {
        await context.Database.EnsureCreatedAsync(cancellationToken);
        context.Notes.Add(new Note { Text = "first" });
        await context.SaveChangesAsync(cancellationToken);
    }

    private Task<Note> ReadAsync() => InNotebook(context => context.Notes.AsNoTracking().SingleAsync(Token));

    // As an endpoint does: read the note, say which version the person edited, change it and save.
    private Task<bool> EditAsync(uint version, string text) => InNotebook(async context =>
    {
        var note = await context.Notes.SingleAsync(Token);
        context.ExpectVersion(note, version);
        note.Text = text;
        return await context.SaveUnlessChangedAsync(Token);
    });

    private Task<TResult> InNotebook<TResult>(Func<NotebookContext, Task<TResult>> body) =>
        InScope((services, _) => body(services.GetRequiredService<NotebookContext>()));
}

public sealed class Note
{
    public long Id { get; set; }

    public required string Text { get; set; }

    public uint Version { get; set; }
}

public sealed class Label
{
    public long Id { get; set; }

    public required string Name { get; set; }
}

public sealed class NotebookContext : DbContext
{
    public NotebookContext(DbContextOptions<NotebookContext> options)
        : base(options)
    {
    }

    public DbSet<Note> Notes => Set<Note>();

    public DbSet<Label> Labels => Set<Label>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("notebook");
        modelBuilder.Entity<Note>().HasRowVersion(note => note.Version);
    }
}
