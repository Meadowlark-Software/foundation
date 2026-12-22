using Meadowlark.Foundation.Platform;
using Meadowlark.Starling.Notes.Persistence;
using Meadowlark.Starling.Notes.Persistence.DependencyInjection;
using Meadowlark.Starling.Notes.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Starling.Notes.Tests;

public sealed class NoteRepositoryTests
{
    private const string Database = "notes-db";
    private const string Ada = "ada";
    private const string Grace = "grace";

    private static readonly DateTimeOffset Morning = new(2026, 12, 4, 9, 0, 0, TimeSpan.Zero);

    private readonly PostgresServer _server;

    public NoteRepositoryTests(PostgresServer server)
    {
        _server = server;
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task EachNoteKeptIsListedWithItsNumberTextAndTime()
    {
        await using var services = await MigratedAsync();
        await using var scope = services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<INoteRepository>();

        var kept = await repository.AddAsync(Ada, "Buy milk", Morning, Token);

        Assert.True(kept.Id > 0);
        Assert.Equal([kept], (await repository.ListNewestAsync(Ada, new PageRequest(), Token))?.Items);
    }

    [Fact]
    public async Task OnlyTheAuthorsNotesAreListedNewestFirstAPageAtATime()
    {
        await using var services = await MigratedAsync();
        await using var scope = services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<INoteRepository>();
        var first = await repository.AddAsync(Ada, "first", Morning, Token);
        var second = await repository.AddAsync(Ada, "second", Morning.AddMinutes(1), Token);
        var sameTime = await repository.AddAsync(Ada, "same time", Morning.AddMinutes(1), Token);
        await repository.AddAsync(Grace, "not Ada's", Morning.AddMinutes(2), Token);

        var newest = await repository.ListNewestAsync(Ada, new PageRequest(Size: 2), Token);
        var rest = await repository.ListNewestAsync(Ada, new PageRequest(newest?.Next, 2), Token);

        Assert.Equal([sameTime, second], newest?.Items);
        Assert.Equal([first], rest?.Items);
        Assert.Null(rest?.Next);
    }

    [Fact]
    public async Task ACursorNoPageGaveIsNotRead()
    {
        await using var services = await MigratedAsync();
        await using var scope = services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<INoteRepository>();

        Assert.Null(await repository.ListNewestAsync(Ada, new PageRequest("made up"), Token));
    }

    private async Task<ServiceProvider> MigratedAsync()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"ConnectionStrings:{Database}"] = await _server.CreateDatabaseAsync(Token),
        });
        builder.AddNotesPersistence(Database);
        var services = builder.Services.BuildServiceProvider();

        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<NotesContext>().Database.MigrateAsync(Token);
        return services;
    }
}
