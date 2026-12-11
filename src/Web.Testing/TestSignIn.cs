using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Web.Testing;

/// <summary>
/// Signs in whoever a request's test headers name, as a session cookie would, so an endpoint sees the same claims without
/// a sign-in flow in every test.
/// </summary>
/// <remarks>
/// The values are percent-encoded, as a header carries only ASCII and a person's name need not be. It believes any
/// request, which is why it lives only in a package that tests use.
/// </remarks>
internal sealed class TestSignIn(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Test";
    public const string KeyHeader = "X-Test-Person-Key";
    public const string NameHeader = "X-Test-Person-Name";
    public const string RolesHeader = "X-Test-Person-Roles";

    /// <summary>Other claims, each <c>type=value</c>, both percent-encoded, joined by commas.</summary>
    public const string ClaimsHeader = "X-Test-Person-Claims";

    /// <summary>
    /// Signs people in by the test headers and, with the fallback policy <c>AddCookieSignIn</c> sets, lets no one else
    /// reach an endpoint unless it allows anonymous requests.
    /// </summary>
    public static void AddTo(IServiceCollection services)
    {
        services.AddAuthentication(SchemeName).AddScheme<AuthenticationSchemeOptions, TestSignIn>(SchemeName, configureOptions: null);
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var claims = new List<Claim>();
        if (Request.Headers[KeyHeader].ToString() is { Length: > 0 } key)
        {
            claims.Add(new Claim(ClaimTypes.NameIdentifier, Uri.UnescapeDataString(key)));
        }

        if (Request.Headers[NameHeader].ToString() is { Length: > 0 } name)
        {
            claims.Add(new Claim(ClaimTypes.Name, Uri.UnescapeDataString(name)));
        }

        if (claims.Count == 0)
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        // Each role percent-encoded on its own, joined by commas, which encoding never leaves in a role.
        claims.AddRange(Request.Headers[RolesHeader].ToString()
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(role => new Claim(ClaimTypes.Role, Uri.UnescapeDataString(role))));
        foreach (var entry in Request.Headers[ClaimsHeader].ToString().Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var (type, value) = entry.Split('=') is [var written, var given] ? (written, given) : (entry, string.Empty);
            claims.Add(new Claim(Uri.UnescapeDataString(type), Uri.UnescapeDataString(value)));
        }

        var person = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName, ClaimTypes.Name, ClaimTypes.Role));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(person, SchemeName)));
    }
}
