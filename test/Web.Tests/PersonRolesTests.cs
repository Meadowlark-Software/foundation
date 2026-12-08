using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class PersonRolesTests : IAsyncLifetime
{
    private const string Admin = "/api/admin";
    private const string Suspended = "suspended";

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
                api.MapGet("mine", () => TypedResults.Ok("mine"));
                api.MapGet("not-suspended", () => TypedResults.Ok("in"))
                    .RequireAuthorization(policy => policy.RequireAssertion(context => !context.User.IsInRole(Suspended)));
                api.MapGet("open", () => TypedResults.Ok("open")).AllowAnonymous();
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
    public async Task WhenTheRolesCannotBeFoundOutARequestThatNeedsARoleAndTheSessionAreAnswered503WithACode()
    {
        var ada = await SignInAsync("ada");
        _table.Unavailable(TimeSpan.FromSeconds(4.2));

        using var admin = await GetAsync(Admin, ada);
        using var session = await GetAsync("/api/session", ada);

        foreach (var answer in new[] { admin, session })
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, answer.StatusCode);
            Assert.Equal("application/problem+json", answer.Content.Headers.ContentType?.MediaType);
            Assert.Equal("5", answer.Headers.RetryAfter?.ToString());
            var problem = await answer.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.Equal(PersonRolesUnavailableException.ProblemCode, problem.GetProperty(Problems.CodeMember).GetString());
            Assert.Equal(5, problem.GetProperty(Problems.RetryAfterSecondsMember).GetInt32());
        }
    }

    [Fact]
    public async Task WhenTheRolesCannotBeFoundOutACheckThatRefusesForARoleHeldRefusesWith503RatherThanLettingThePersonIn()
    {
        _table.Give("ada", Suspended);
        var ada = await SignInAsync("ada");
        Assert.Equal(HttpStatusCode.Forbidden, (await GetAsync("/api/not-suspended", ada)).StatusCode);
        _table.Unavailable(retryAfter: null);

        using var refused = await GetAsync("/api/not-suspended", ada);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, refused.StatusCode);
        Assert.Null(refused.Headers.RetryAfter);
        Assert.DoesNotContain(_site.Logs.GetSnapshot(), log => log.Level >= LogLevel.Error);
    }

    [Fact]
    public async Task WhenTheRolesCannotBeFoundOutEveryEndpointThatNeedsSomeoneSignedInIs503AndOnesOpenToEveryoneStillAnswer()
    {
        var ada = await SignInAsync("ada");
        _table.Unavailable(retryAfter: null);

        using var mine = await GetAsync("/api/mine", ada);
        using var open = await GetAsync("/api/open", ada);
        using var anonymous = await GetAsync(Admin, cookie: null);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, mine.StatusCode);
        Assert.Equal(HttpStatusCode.OK, open.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    [Fact]
    public async Task AVeryLongWaitIsSaidAsADay()
    {
        var ada = await SignInAsync("ada");
        _table.Unavailable(TimeSpan.MaxValue);

        using var refused = await GetAsync("/api/mine", ada);

        Assert.Equal(TimeSpan.FromDays(1), refused.Headers.RetryAfter?.Delta);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AServicesOwnAuthorizationResultHandlerStaysWhicheverIsRegisteredFirst(bool ownFirst)
    {
        var builder = WebApplication.CreateSlimBuilder();
        if (ownFirst)
        {
            builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, OwnResultHandler>();
        }

        builder.AddPersonRoles<TableRoles>();
        if (!ownFirst)
        {
            builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, OwnResultHandler>();
        }

        var handler = Assert.Single(builder.Services, service => service.ServiceType == typeof(IAuthorizationMiddlewareResultHandler));
        Assert.Equal(typeof(OwnResultHandler), handler.ImplementationType);
    }

    [Fact]
    public async Task TheRolesAreNotAskedForARequestToAnEndpointOpenToEveryoneOrToNoEndpoint()
    {
        var ada = await SignInAsync("ada");

        using var open = await GetAsync("/api/open", ada);
        using var missing = await GetAsync("/api/missing", ada);
        Assert.Equal(0, _table.Asked);
        using var mine = await GetAsync("/api/mine", ada);

        Assert.Equal(HttpStatusCode.OK, open.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(1, _table.Asked);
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
        private bool _unavailable;
        private TimeSpan? _retryAfter;
        private int _asked;

        public int Asked => Volatile.Read(ref _asked);

        public void Unavailable(TimeSpan? retryAfter)
        {
            lock (_roles)
            {
                _unavailable = true;
                _retryAfter = retryAfter;
            }
        }

        public void Give(string person, params string[] roles)
        {
            lock (_roles)
            {
                _roles[person] = roles;
            }
        }

        public IReadOnlyCollection<string> Of(string person)
        {
            Interlocked.Increment(ref _asked);
            lock (_roles)
            {
                if (_unavailable)
                {
                    throw new PersonRolesUnavailableException("The table cannot be read.") { RetryAfter = _retryAfter };
                }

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

    /// <summary>A result handler of a service's own, which must stay the one ASP.NET uses.</summary>
    internal sealed class OwnResultHandler : IAuthorizationMiddlewareResultHandler
    {
        private readonly AuthorizationMiddlewareResultHandler _aspNet = new();

        public Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult) =>
            _aspNet.HandleAsync(next, context, policy, authorizeResult);
    }
}
