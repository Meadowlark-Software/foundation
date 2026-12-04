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
    private const string Ada = "ada";
    private const string PersonHeader = "X-Test-Person";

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

                // Stands in for sign-in: the person a test names in a header is the signed-in person.
                app.Use((context, next) =>
                {
                    var person = context.Request.Headers[PersonHeader].ToString();
                    if (person.Length > 0)
                    {
                        context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, person)], "test"));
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

    [Fact]
    public async Task TheSignedInPersonsNotesAreListed()
    {
        _notes.ListAsync(Ada, Arg.Any<CancellationToken>()).Returns([BuyMilk]);

        using var response = await SendAsync(new HttpRequestMessage(HttpMethod.Get, Notes));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var listed = await response.Content.ReadFromJsonAsync<Note[]>(Token);
        Assert.NotNull(listed);
        Assert.Equal([BuyMilk], listed);
    }

    [Fact]
    public async Task TheNoteWrittenIsAnsweredAsCreated()
    {
        _notes.WriteAsync(Ada, new NewNote { Text = "Buy milk" }, Arg.Any<CancellationToken>()).Returns(new WriteNoteOutcome.Written(BuyMilk));

        using var response = await SendAsync(new HttpRequestMessage(HttpMethod.Post, Notes) { Content = JsonContent.Create(new NewNote { Text = "Buy milk" }) });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(BuyMilk, await response.Content.ReadFromJsonAsync<Note>(Token));
    }

    [Fact]
    public async Task TheRefusedNoteIsAnsweredAsAProblemWithTheFieldAndItsCode()
    {
        _notes.WriteAsync(Ada, Arg.Any<NewNote>(), Arg.Any<CancellationToken>()).Returns(new WriteNoteOutcome.Refused("tooLong"));

        using var response = await SendAsync(new HttpRequestMessage(HttpMethod.Post, Notes) { Content = JsonContent.Create(new NewNote { Text = "long" }) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token));
        Assert.Equal("tooLong", problem.RootElement.GetProperty("errors").GetProperty("text")[0].GetString());
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request)
    {
        using (request)
        {
            request.Headers.Add(PersonHeader, Ada);
            return await _site.Client.SendAsync(request, Token);
        }
    }
}
