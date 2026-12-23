using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Web.Testing;

/// <summary>
/// Represents an authentication handler that signs in the person a request's test headers name, with the claims a session
/// cookie would give.
/// </summary>
/// <remarks>
/// The values are percent-encoded, because a header carries only ASCII. The handler trusts every request, so it must never
/// be in a package that a service uses.
/// </remarks>
internal sealed class TestSignIn(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = TestPeople.AuthenticationType;
    public const string KeyHeader = "X-Test-Person-Key";
    public const string NameHeader = "X-Test-Person-Name";
    public const string RolesHeader = "X-Test-Person-Roles";

    /// <summary>Represents the header of additional claims, as comma-separated <c>type=value</c> pairs with both parts percent-encoded.</summary>
    public const string ClaimsHeader = "X-Test-Person-Claims";

    /// <summary>
    /// Registers the test sign-in and the fallback policy <c>AddCookieSignIn</c> sets, which requires a signed-in person for
    /// every endpoint that does not allow anonymous requests.
    /// </summary>
    public static void AddTo(IServiceCollection services)
    {
        services.AddAuthentication(SchemeName).AddScheme<AuthenticationSchemeOptions, TestSignIn>(SchemeName, configureOptions: null);
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
    }

    /// <summary>Adds the headers that name a person, which <see cref="PersonOf"/> reads back.</summary>
    /// <exception cref="ArgumentException">Neither <paramref name="key"/> nor <paramref name="name"/> is given.</exception>
    public static void Name(
        HttpHeaders headers, string? key, string? name, IReadOnlyCollection<string>? roles, IReadOnlyCollection<Claim> claims)
    {
        if (string.IsNullOrEmpty(key) && string.IsNullOrEmpty(name))
        {
            throw new ArgumentException("A person needs a key, a name, or both. For requests with no one signed in, use the site's Client.", nameof(key));
        }

        if (!string.IsNullOrEmpty(key))
        {
            headers.Add(KeyHeader, Uri.EscapeDataString(key));
        }

        if (!string.IsNullOrEmpty(name))
        {
            headers.Add(NameHeader, Uri.EscapeDataString(name));
        }

        if (roles is { Count: > 0 })
        {
            headers.Add(RolesHeader, string.Join(',', roles.Select(Uri.EscapeDataString)));
        }

        if (claims.Count > 0)
        {
            headers.Add(ClaimsHeader, string.Join(',', claims.Select(claim => $"{Uri.EscapeDataString(claim.Type)}={Uri.EscapeDataString(claim.Value)}")));
        }
    }

    /// <summary>Reads the person a request's test headers name, or returns <see langword="null"/> if they name no one.</summary>
    public static ClaimsPrincipal? PersonOf(HttpRequest request)
    {
        var key = request.Headers[KeyHeader].ToString();
        var name = request.Headers[NameHeader].ToString();
        if (key.Length == 0 && name.Length == 0)
        {
            return null;
        }

        // Each role is percent-encoded, which leaves no commas in it, so a comma always separates two roles.
        var roles = request.Headers[RolesHeader].ToString()
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(Uri.UnescapeDataString)
            .ToList();
        var claims = new List<Claim>();
        foreach (var entry in request.Headers[ClaimsHeader].ToString().Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var (type, value) = entry.Split('=') is [var written, var given] ? (written, given) : (entry, string.Empty);
            claims.Add(new Claim(Uri.UnescapeDataString(type), Uri.UnescapeDataString(value)));
        }

        return TestPeople.SignedIn(
            key.Length > 0 ? Uri.UnescapeDataString(key) : null, name.Length > 0 ? Uri.UnescapeDataString(name) : null, roles, claims);
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
        Task.FromResult(PersonOf(Request) is { } person
            ? AuthenticateResult.Success(new AuthenticationTicket(person, SchemeName))
            : AuthenticateResult.NoResult());
}
