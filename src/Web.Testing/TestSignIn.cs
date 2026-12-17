using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Web.Testing;

/// <summary>
/// Represents an authentication handler that signs in whoever a request's test headers name, with the claims a session
/// cookie would give, so tests need no sign-in flow.
/// </summary>
/// <remarks>
/// The values are percent-encoded, because a header carries only ASCII. It trusts any request, so it exists only in a
/// package that tests use.
/// </remarks>
internal sealed class TestSignIn(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Test";
    public const string KeyHeader = "X-Test-Person-Key";
    public const string NameHeader = "X-Test-Person-Name";
    public const string RolesHeader = "X-Test-Person-Roles";

    /// <summary>Represents the header of other claims, each <c>type=value</c> with both percent-encoded, separated by commas.</summary>
    public const string ClaimsHeader = "X-Test-Person-Claims";

    /// <summary>
    /// Registers the test sign-in and the fallback policy <c>AddCookieSignIn</c> sets, so only signed-in people reach an
    /// endpoint unless it allows anonymous requests.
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
