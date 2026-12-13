using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Sessions;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class PersonCheckTests : IAsyncLifetime
{
    private const string Orders = "/api/orders";
    private const string Welcome = "/api/welcome";
    private const string SignIn = "/api/test-sign-in";
    private const string Ada = "person-17";
    private const string Grace = "person-23";

    private readonly AccountsCheck _accounts = new();
    private readonly LoopbackSite _site;

    public PersonCheckTests() =>
        _site = WebSite.Create(
            app =>
            {
                app.UseProblemAnswers();
                app.UseRouting();
                app.UseAuthentication();
                app.UseAuthorization();
                app.MapPost(SignIn, (HttpContext context, string person) => context.SignInAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, person)], CookieAuthenticationDefaults.AuthenticationScheme)))).AllowAnonymous();
                app.MapGet(Orders, () => TypedResults.Ok(Array.Empty<string>()));
                app.MapGet(Welcome, (ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier) ?? "no one").AllowAnonymous();
            },
            register: builder =>
            {
                builder.AddCookieSignIn();
                builder.Services.AddSingleton(_accounts);
                builder.AddPersonCheck<AccountsCheckInScope>();
            });

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _site.StartAsync(Token);

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    [Fact]
    public async Task ASessionTheCheckRefusesEndsAndAnotherPersonsStands()
    {
        var ada = await SignInAsync(Ada);
        var grace = await SignInAsync(Grace);
        _accounts.Deleted.Add(Ada);

        using var refused = await GetAsync(Orders, ada);
        using var kept = await GetAsync(Orders, grace);

        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        Assert.Contains("expires=Thu, 01 Jan 1970", refused.Headers.GetValues("Set-Cookie").Single(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, kept.StatusCode);
    }

    [Fact]
    public async Task WhenTheCheckCannotTellTheRequestIsAnswered503AndTheSessionKept()
    {
        var ada = await SignInAsync(Ada);
        _accounts.Down = true;

        using var unavailable = await GetAsync(Orders, ada);
        var problem = JsonElement.Parse(await unavailable.Content.ReadAsStringAsync(Token));
        _accounts.Down = false;
        using var after = await GetAsync(Orders, ada);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
        Assert.Equal("accountsUnavailable", problem.GetProperty(Problems.CodeMember).GetString());
        Assert.Equal("5", unavailable.Headers.RetryAfter?.ToString());
        Assert.False(unavailable.Headers.Contains("Set-Cookie"));
        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
    }

    [Fact]
    public async Task AnEndpointThatAllowsAnonymousRequestsNeverAsks()
    {
        var ada = await SignInAsync(Ada);
        _accounts.Down = true;

        using var welcome = await GetAsync(Welcome, ada);

        Assert.Equal(HttpStatusCode.OK, welcome.StatusCode);
        Assert.Equal(0, _accounts.Asked);
    }

    [Fact]
    public void ASecondCheckIsRefused()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.AddPersonCheck<AccountsCheckInScope>();

        Assert.Throws<InvalidOperationException>(() => builder.AddPersonCheck<AccountsCheckInScope>());
    }

    private async Task<string> SignInAsync(string person)
    {
        using var response = await _site.Client.PostAsync($"{SignIn}?person={person}", null, Token);
        return response.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
    }

    private Task<HttpResponseMessage> GetAsync(string path, string cookie)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("Cookie", cookie);
        return _site.Client.SendAsync(request, Token);
    }

    private sealed class AccountsCheck
    {
        public HashSet<string> Deleted { get; } = [];

        public bool Down { get; set; }

        public int Asked { get; set; }
    }

    private sealed class AccountsCheckInScope : IPersonCheck
    {
        private readonly AccountsCheck _accounts;

        public AccountsCheckInScope(AccountsCheck accounts) => _accounts = accounts;

        public ValueTask<bool> MayKeepSessionAsync(ClaimsPrincipal person, CancellationToken cancellationToken)
        {
            _accounts.Asked++;
            return _accounts.Down
                ? throw new ServiceUnavailableException("The accounts could not be read.") { Code = "accountsUnavailable", RetryAfter = TimeSpan.FromSeconds(5) }
                : ValueTask.FromResult(!_accounts.Deleted.Contains(person.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty));
        }
    }
}
