using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Mvc;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class ApiSiteControllerTests : IAsyncLifetime
{
    private readonly ApiSite _site = new(new ApiSiteOptions { Controllers = [typeof(ShelfController)] });

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _site.StartAsync(Token);

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    [Fact]
    public async Task AHostedControllerAnswersUnderThePrefixAsTheSignedInPerson()
    {
        using var response = await _site.ClientSignedInAs(key: "7", name: "Ada").GetAsync("/api/shelf/mine", Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("7 Ada", await response.Content.ReadAsStringAsync(Token));
    }

    [Fact]
    public async Task AHostedControllerIsBehindTheSiteSignInAndRoles()
    {
        using var anonymous = await _site.Client.GetAsync("/api/shelf/mine", Token);
        using var refused = await _site.ClientSignedInAs(key: "7").DeleteAsync("/api/shelf", Token);
        using var admitted = await _site.ClientSignedInAs(key: "7", roles: ["librarian"]).DeleteAsync("/api/shelf", Token);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, admitted.StatusCode);
    }

    [Fact]
    public async Task AnInvalidBodyIsRefusedAsAProblemNamingTheField()
    {
        using var response = await _site.ClientSignedInAs(key: "7").PostAsJsonAsync("/api/shelf", new { title = "" }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.True(problem.GetProperty("errors").TryGetProperty("title", out _), problem.ToString());
    }

    [Fact]
    public async Task OnlyTheGivenControllersAreHosted()
    {
        using var response = await _site.ClientSignedInAs(key: "7").GetAsync("/api/visible", Token);
        using var unprefixed = await _site.ClientSignedInAs(key: "7").GetAsync("/shelf/mine", Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unprefixed.StatusCode);
    }

    [Fact]
    public async Task ControllersMappedOnTheApiGroupAnswerUnderThePipelinesPrefix()
    {
        await using var site = WebSite.Create(
            app =>
            {
                app.UseWebDefaults(new WebPipeline { ApiPrefix = "v1", ServesClientFiles = false });
                app.MapApi().MapControllers();
            },
            register: builder => builder.Services.AddControllers().AddApplicationPart(typeof(ShelfController).Assembly));
        await site.StartAsync(Token);

        using var prefixed = await site.Client.GetAsync("/v1/shelf/open", Token);
        using var unprefixed = await site.Client.GetAsync("/shelf/open", Token);

        Assert.Equal("open", await prefixed.Content.ReadAsStringAsync(Token));
        Assert.True(prefixed.Headers.CacheControl?.NoStore, "The API's answers are not stored.");

        // Outside the prefix, a path is the client's page, not the controller.
        Assert.Equal("text/html", unprefixed.Content.Headers.ContentType?.MediaType);
    }

    // The document once left out the group's prefix, so a client generated from it called paths that do not exist.
    [Theory]
    [InlineData("", "/v1/shelf/open")]
    [InlineData("admin", "/v1/admin/shelf/open")]
    public async Task TheDocumentGivesAControllerThePathItAnswersOn(string group, string path)
    {
        await using var site = WebSite.Create(
            app =>
            {
                app.UseWebDefaults(new WebPipeline { ApiPrefix = "v1", ServesClientFiles = false });
                app.MapOpenApi().AllowAnonymous();
                app.MapApi().MapGroup(group).MapControllers();
            },
            register: AddShelfAndDocument);
        await site.StartAsync(Token);

        using var answer = await site.Client.GetAsync(path, Token);
        var paths = await DocumentedPathsAsync(site);

        Assert.Equal("open", await answer.Content.ReadAsStringAsync(Token));
        Assert.Contains(path, paths);
        Assert.DoesNotContain("/shelf/open", paths);
    }

    [Fact]
    public async Task TheDocumentKeepsThePathOfAControllerMappedOnNoGroup()
    {
        await using var site = WebSite.Create(
            app =>
            {
                app.UseWebDefaults(new WebPipeline { ServesClientFiles = false });
                app.MapOpenApi().AllowAnonymous();
                app.MapControllers();
            },
            register: AddShelfAndDocument);
        await site.StartAsync(Token);

        Assert.Contains("/shelf/open", await DocumentedPathsAsync(site));
    }

    [Fact]
    public void AControllerUnitTestCanRunAsASignedInPerson()
    {
        var controller = new ShelfController
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = TestPeople.SignedIn(key: "7", name: "Ada") } },
        };

        Assert.Equal("7 Ada", controller.Mine());
    }

    private static void AddShelfAndDocument(WebApplicationBuilder builder)
    {
        builder.Services.AddControllers().AddApplicationPart(typeof(ShelfController).Assembly);
        builder.Services.AddOpenApi();
    }

    private static async Task<List<string>> DocumentedPathsAsync(LoopbackSite site)
    {
        var document = await site.Client.GetFromJsonAsync<JsonElement>("/openapi/v1.json", Token);
        return [.. document.GetProperty("paths").EnumerateObject().Select(path => path.Name)];
    }
}

[ApiController]
[Route("shelf")]
public sealed class ShelfController : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("open")]
    public IActionResult Open() => Content("open");

    [HttpGet("mine")]
    public string Mine() => $"{User.FindFirstValue(ClaimTypes.NameIdentifier)} {User.Identity?.Name}";

    [HttpPost]
    public IActionResult Add(Book book) => Ok(book.Title);

    [Authorize(Roles = "librarian")]
    [HttpDelete]
    public IActionResult Clear() => NoContent();

    public sealed record Book
    {
        [Required]
        public required string Title { get; init; }
    }
}
