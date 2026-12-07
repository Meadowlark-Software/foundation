using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class PersonRolesTests : IAsyncLifetime
{
    private const string Admin = "/api/admin";

    private readonly RoleTable _table = new();
    private readonly LoopbackSite _site;

    public PersonRolesTests()
    {
        _site = WebSite.Create(
            app =>
            {
                app.UseWebDefaults(new WebPipeline { ServesClientFiles = false });
                app.MapPost("/test-sign-in/{name}", (HttpContext context, string name) => SignInAsync(context, name)).AllowAnonymous();
                var api = app.MapApi("api");
                api.MapGet("admin", () => TypedResults.Ok("secrets")).RequireRole("admin", "owner");
            },
            register: builder =>
            {
                builder.AddCookieSignIn();
                builder.Services.AddSingleton(_table);
                builder.AddPersonRoles<TableRoles>();
            });
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _site.StartAsync(Token);

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    [Fact]
    public async Task APersonHasTheRolesTheServiceGivesThemAndTheSessionAnswersThemInOrder()
    {
        _table.Give("ada", "owner", "admin", "owner");
        var ada = await SignInAsync("ada");

        using var session = await GetAsync("/api/session", ada);
        var answer = await session.Content.ReadFromJsonAsync<SessionEndpointExtensions.SessionAnswer>(Token);

        Assert.Equal(["admin", "owner"], answer?.Roles);
        Assert.Equal(HttpStatusCode.OK, (await GetAsync(Admin, ada)).StatusCode);
    }

    [Fact]
    public async Task AnEndpointThatRequiresARoleRefusesAPersonWithoutOneWith403AndNoOneWith401()
    {
        var bob = await SignInAsync("bob");

        using var refused = await GetAsync(Admin, bob);
        using var anonymous = await GetAsync(Admin, cookie: null);

        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Equal("application/problem+json", refused.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    [Fact]
    public async Task AChangeToAPersonsRolesCountsFromTheirNextRequestWithoutSigningInAgain()
    {
        _table.Give("ada", "admin");
        var ada = await SignInAsync("ada");
        Assert.Equal(HttpStatusCode.OK, (await GetAsync(Admin, ada)).StatusCode);

        _table.Give("ada");

        Assert.Equal(HttpStatusCode.Forbidden, (await GetAsync(Admin, ada)).StatusCode);
    }

    [Fact]
    public void RequireRoleWithNoRoleWouldLetNoOneInAndIsRefused()
    {
        var builder = WebApplication.CreateSlimBuilder();
        var app = builder.Build();

        Assert.Throws<ArgumentException>(() => app.MapGet("/nothing", () => "nothing").RequireRole());
    }

    [Fact]
    public async Task AnApiSitesTestPersonCarriesTheRolesTheTestGivesThem()
    {
        await using var site = new ApiSite(new ApiSiteOptions { Map = api => api.MapGet("admin", () => "secrets").RequireRole("admin") });
        await site.StartAsync(Token);

        using var admitted = await site.ClientSignedInAs(key: "1", roles: ["admin"]).GetAsync(Admin, Token);
        using var refused = await site.ClientSignedInAs(key: "2", roles: ["reader"]).GetAsync(Admin, Token);

        Assert.Equal(HttpStatusCode.OK, admitted.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
    }

    private static async Task SignInAsync(HttpContext context, string name) =>
        await context.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, name)], CookieAuthenticationDefaults.AuthenticationScheme)));

    private async Task<string> SignInAsync(string name)
    {
        using var response = await _site.Client.PostAsync($"/test-sign-in/{name}", null, Token);
        return response.Headers.TryGetValues("Set-Cookie", out var cookies)
            ? cookies.Single().Split(';')[0]
            : throw new InvalidOperationException("Signing in set no cookie.");
    }

    private async Task<HttpResponseMessage> GetAsync(string path, string? cookie)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (cookie is not null)
        {
            request.Headers.Add("Cookie", cookie);
        }

        return await _site.Client.SendAsync(request, Token);
    }

    /// <summary>The roles each person has, as a service's own table would hold them.</summary>
    internal sealed class RoleTable
    {
        private readonly Dictionary<string, string[]> _roles = new(StringComparer.Ordinal);

        public void Give(string person, params string[] roles)
        {
            lock (_roles)
            {
                _roles[person] = roles;
            }
        }

        public IReadOnlyCollection<string> Of(string person)
        {
            lock (_roles)
            {
                return _roles.GetValueOrDefault(person) ?? [];
            }
        }
    }

    /// <summary>Reads the roles from the table, as a service's own <see cref="IPersonRoles"/> would from its database.</summary>
    internal sealed class TableRoles : IPersonRoles
    {
        private readonly RoleTable _table;

        public TableRoles(RoleTable table)
        {
            _table = table;
        }

        public ValueTask<IReadOnlyCollection<string>> RolesOfAsync(string person, CancellationToken cancellationToken) =>
            ValueTask.FromResult(_table.Of(person));
    }
}
