using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Meadowlark.Foundation.Web.Testing;
using Meadowlark.Starling.Notes.Services;
using Meadowlark.Starling.Notes.WebApi;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Meadowlark.Starling.Notes.Tests;

public sealed class NoteEndpointsTests : IAsyncLifetime
{
    private const string Notes = "/api/notes";
    private const string AdaKey = "4f1c2a9e";
    private const string AdaName = "Ada";

    private static readonly Note BuyMilk = new() { Id = 7, Text = "Buy milk", WrittenAt = new(2026, 12, 4, 9, 0, 0, TimeSpan.Zero) };

    private readonly INoteService _notes = Substitute.For<INoteService>();
    private readonly ApiSite _site;

    public NoteEndpointsTests()
    {
        _site = new ApiSite(new ApiSiteOptions
        {
            Register = builder => builder.Services.AddSingleton(_notes),
            Map = api => api.MapNotes(),
        });
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private HttpClient Ada => _site.ClientSignedInAs(AdaKey, AdaName);

    public async ValueTask InitializeAsync() => await _site.StartAsync(Token);

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    // Notes were once kept under the person's name, so two people of the same name shared them.
    [Fact]
    public async Task TheSignedInPersonsNotesAreListedByTheirKeyNotTheirName()
    {
        _notes.ListAsync(AdaKey, Arg.Any<CancellationToken>()).Returns([BuyMilk]);
        _notes.ListAsync(AdaName, Arg.Any<CancellationToken>()).Returns([]);

        Assert.Equal([BuyMilk], await Ada.GetFromJsonAsync<IReadOnlyList<Note>>(Notes, Token));
    }

    [Fact]
    public async Task APersonSignedInWithNoKeyIsKnownByTheirName()
    {
        _notes.ListAsync(AdaName, Arg.Any<CancellationToken>()).Returns([BuyMilk]);

        Assert.Equal([BuyMilk], await _site.ClientSignedInAs(name: AdaName).GetFromJsonAsync<IReadOnlyList<Note>>(Notes, Token));
    }

    [Fact]
    public async Task NoOneSignedInIsAnsweredUnauthorized()
    {
        using var response = await _site.Client.GetAsync(Notes, Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task TheNoteWrittenIsAnsweredAsCreated()
    {
        _notes.WriteAsync(AdaKey, new NewNote { Text = "Buy milk" }, Arg.Any<CancellationToken>()).Returns(new WriteNoteOutcome.Written(BuyMilk));

        using var response = await Ada.PostAsJsonAsync(Notes, new NewNote { Text = "Buy milk" }, Token);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(BuyMilk, await response.Content.ReadFromJsonAsync<Note>(Token));
    }

    [Fact]
    public async Task TheRefusedNoteIsAnsweredAsAProblemWithTheFieldAndItsCode()
    {
        _notes.WriteAsync(AdaKey, Arg.Any<NewNote>(), Arg.Any<CancellationToken>()).Returns(new WriteNoteOutcome.Refused("tooLong"));

        using var response = await Ada.PostAsJsonAsync(Notes, new NewNote { Text = "long" }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token));
        Assert.Equal("tooLong", problem.RootElement.GetProperty("errors").GetProperty("text")[0].GetString());
    }
}
