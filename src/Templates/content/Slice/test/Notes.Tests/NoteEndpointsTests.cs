using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Meadowlark.Foundation.Web;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Testing;
using Meadowlark.Starling.Notes.Services;
using Meadowlark.Starling.Notes.WebApi;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Meadowlark.Starling.Notes.Tests;

public sealed class NoteEndpointsTests : IAsyncLifetime
{
    private const string Notes = "/api/notes";
    private const string AdaKey = "4f1c2a9e";
    private const string AdaName = "Ada";
    private const string KeyHeader = "X-Test-Key";
    private const string NameHeader = "X-Test-Name";

    private static readonly Note BuyMilk = new() { Id = 7, Text = "Buy milk", WrittenAt = new(2026, 12, 4, 9, 0, 0, TimeSpan.Zero) };

    private readonly INoteService _notes = Substitute.For<INoteService>();
    private readonly LoopbackSite _site;

    public NoteEndpointsTests()
    {
        _site = new LoopbackSite(new LoopbackSiteOptions
        {
            Register = builder =>
            {
                builder.AddWebDefaults();
                builder.Services.AddAuthorization();
                builder.Services.AddSingleton(_notes);
            },
            Pipeline = app =>
            {
                app.UseProblemAnswers();
                app.UseRouting();

                // Stands in for sign-in: the key and name a test gives in headers are the signed-in person's claims.
                app.Use((context, next) =>
                {
                    var claims = new List<Claim>();
                    if (context.Request.Headers[KeyHeader].ToString() is { Length: > 0 } key)
                    {
                        claims.Add(new Claim(ClaimTypes.NameIdentifier, key));
                    }

                    if (context.Request.Headers[NameHeader].ToString() is { Length: > 0 } name)
                    {
                        claims.Add(new Claim(ClaimTypes.Name, name));
                    }

                    if (claims.Count > 0)
                    {
                        context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
                    }

                    return next(context);
                });
                app.UseAuthorization();
                app.MapGroup("api").MapNotes();
            },
        });
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _site.StartAsync(Token);

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    // Notes were once kept under the person's name, so two people of the same name shared them.
    [Fact]
    public async Task TheSignedInPersonsNotesAreListedByTheirKeyNotTheirName()
    {
        _notes.ListAsync(AdaKey, Arg.Any<CancellationToken>()).Returns([BuyMilk]);
        _notes.ListAsync(AdaName, Arg.Any<CancellationToken>()).Returns([]);

        using var response = await SendAsync(new HttpRequestMessage(HttpMethod.Get, Notes));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var listed = await response.Content.ReadFromJsonAsync<Note[]>(Token);
        Assert.NotNull(listed);
        Assert.Equal([BuyMilk], listed);
    }

    [Fact]
    public async Task APersonSignedInWithNoKeyIsKnownByTheirName()
    {
        _notes.ListAsync(AdaName, Arg.Any<CancellationToken>()).Returns([BuyMilk]);
        using var request = new HttpRequestMessage(HttpMethod.Get, Notes);
        request.Headers.Add(NameHeader, AdaName);

        using var response = await _site.Client.SendAsync(request, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var listed = await response.Content.ReadFromJsonAsync<Note[]>(Token);
        Assert.NotNull(listed);
        Assert.Equal([BuyMilk], listed);
    }

    [Fact]
    public async Task TheNoteWrittenIsAnsweredAsCreated()
    {
        _notes.WriteAsync(AdaKey, new NewNote { Text = "Buy milk" }, Arg.Any<CancellationToken>()).Returns(new WriteNoteOutcome.Written(BuyMilk));

        using var response = await SendAsync(new HttpRequestMessage(HttpMethod.Post, Notes) { Content = JsonContent.Create(new NewNote { Text = "Buy milk" }) });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(BuyMilk, await response.Content.ReadFromJsonAsync<Note>(Token));
    }

    [Fact]
    public async Task TheRefusedNoteIsAnsweredAsAProblemWithTheFieldAndItsCode()
    {
        _notes.WriteAsync(AdaKey, Arg.Any<NewNote>(), Arg.Any<CancellationToken>()).Returns(new WriteNoteOutcome.Refused("tooLong"));

        using var response = await SendAsync(new HttpRequestMessage(HttpMethod.Post, Notes) { Content = JsonContent.Create(new NewNote { Text = "long" }) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token));
        Assert.Equal("tooLong", problem.RootElement.GetProperty("errors").GetProperty("text")[0].GetString());
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request)
    {
        using (request)
        {
            request.Headers.Add(KeyHeader, AdaKey);
            request.Headers.Add(NameHeader, AdaName);
            return await _site.Client.SendAsync(request, Token);
        }
    }
}
