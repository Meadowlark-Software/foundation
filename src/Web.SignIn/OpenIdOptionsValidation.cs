using System.Globalization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Meadowlark.Foundation.Web.SignIn;

/// <summary>
/// Represents a validator that checks a service has not changed the OpenID Connect options that keep sign-in secure and
/// working behind the cross-site guard: the authorization code flow with PKCE, a nonce, a signed, unexpired ID token for
/// this client, HTTPS metadata outside development, the response in the query, and the session cookie as the sign-in
/// scheme.
/// </summary>
/// <remarks>
/// Options validation runs after every <c>Configure</c> and <c>PostConfigure</c>, so it sees the options the handler
/// uses, whatever order the service set them in.
/// </remarks>
internal sealed class OpenIdOptionsValidation : IValidateOptions<OpenIdConnectOptions>
{
    private readonly bool _development;

    public OpenIdOptionsValidation(IHostEnvironment environment)
    {
        _development = environment.IsDevelopment();
    }

    public ValidateOptionsResult Validate(string? name, OpenIdConnectOptions options)
    {
        if (name != OpenIdConnectDefaults.AuthenticationScheme)
        {
            return ValidateOptionsResult.Skip;
        }

        var changed = new List<string>();
        Expect(changed, "ResponseType", options.ResponseType, OpenIdConnectResponseType.Code);
        Expect(changed, "ResponseMode", options.ResponseMode, OpenIdConnectResponseMode.Query);
        Expect(changed, "UsePkce", options.UsePkce, true);
        Expect(changed, "SignInScheme", options.SignInScheme, CookieAuthenticationDefaults.AuthenticationScheme);
        Expect(changed, "ProtocolValidator.RequireNonce", options.ProtocolValidator.RequireNonce, true);
        Expect(changed, "TokenValidationParameters.ValidateIssuer", options.TokenValidationParameters.ValidateIssuer, true);
        Expect(changed, "TokenValidationParameters.ValidateAudience", options.TokenValidationParameters.ValidateAudience, true);
        Expect(changed, "TokenValidationParameters.ValidateLifetime", options.TokenValidationParameters.ValidateLifetime, true);
        Expect(changed, "TokenValidationParameters.RequireSignedTokens", options.TokenValidationParameters.RequireSignedTokens, true);
        if (!_development)
        {
            Expect(changed, "RequireHttpsMetadata", options.RequireHttpsMetadata, true);
        }

        return changed.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                $"The OpenID Connect options were changed: {string.Join("; ", changed)}. They keep signing in to the code flow "
                + "with PKCE, the provider's own signed and current ID token, and an answer the cross-site guard lets through, "
                + "so AddOpenIdSignIn's configureOpenId may set its events and scopes but not these.");
    }

    private static void Expect<T>(List<string> changed, string option, T actual, T expected)
    {
        if (!EqualityComparer<T>.Default.Equals(actual, expected))
        {
            changed.Add(string.Create(CultureInfo.InvariantCulture, $"{option} is {Show(actual)}, expected {Show(expected)}"));
        }
    }

    private static string Show<T>(T value) => value is null ? "not set" : string.Create(CultureInfo.InvariantCulture, $"'{value}'");
}
