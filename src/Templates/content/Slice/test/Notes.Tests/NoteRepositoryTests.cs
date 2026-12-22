using Meadowlark.Foundation.Platform;
using Meadowlark.Starling.Notes.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Starling.Notes.Tests;

public sealed class NoteRepositoryTests
{
    private const string Ada = "ada";
    private const string Grace = "grace";

    private static readonly DateTimeOffset Morning = new(2026, 12, 4, 9, 0, 0, TimeSpan.Zero);

    private readonly NotesDatabase _database = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task EachNoteKeptIsListedWithItsNumberTextAndTime()
    {
        await using var scope = await _database.CreateScopeAsync(Token);
        var repository = scope.ServiceProvider.GetRequiredService<INoteRepository>();

        var kept = await repository.AddAsync(Ada, "Buy milk", Morning, Token);

        Assert.True(kept.Id > 0);
        Assert.Equal([kept], (await repository.ListNewestAsync(Ada, new PageRequest(), Token))?.Items);
    }

    [Fact]
    public async Task OnlyTheAuthorsNotesAreListedNewestFirstAPageAtATime()
    {
        await using var scope = await _database.CreateScopeAsync(Token);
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
        await using var scope = await _database.CreateScopeAsync(Token);
        var repository = scope.ServiceProvider.GetRequiredService<INoteRepository>();

        Assert.Null(await repository.ListNewestAsync(Ada, new PageRequest("made up"), Token));
    }
}
