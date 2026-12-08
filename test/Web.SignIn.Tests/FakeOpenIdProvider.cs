using System.Net;
using System.Security.Cryptography;
using System.Text;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Meadowlark.Foundation.Web.SignIn.Tests;

/// <summary>
/// An OpenID Connect provider on a loopback port, with the discovery document, keys, authorization endpoint and token
/// endpoint the code flow uses, which signs in one person, and refuses a code whose PKCE verifier does not match.
/// </summary>
internal sealed class FakeOpenIdProvider : IAsyncDisposable
{
    public const string Code = "the-authorization-code";
    private const string KeyId = "fake-provider-key";

    private readonly RSA _rsa = RSA.Create(2048);
    private readonly LoopbackSite _site;
    private readonly string _clientId;
    private readonly string _clientSecret;
    // Each kept once, in order, when the site's RoleClaim names them.
    private static readonly string[] Roles = ["reader", "admin", "reader"];

    private readonly string _subject;
    private readonly string _name;
    private readonly TimeProvider _time;
    private Dictionary<string, string> _authorization = new(StringComparer.Ordinal);

    public FakeOpenIdProvider(string clientId, string clientSecret, string subject, string name, TimeProvider time)
    {
        _clientId = clientId;
        _clientSecret = clientSecret;
        _subject = subject;
        _name = name;
        _time = time;
        _site = new LoopbackSite(new LoopbackSiteOptions
        {
            Pipeline = app =>
            {
                app.MapGet("/.well-known/openid-configuration", (HttpRequest request) => TypedResults.Ok(Discovery(Issuer(request))));
                app.MapGet("/jwks", Keys);
                app.MapGet("/authorize", Authorize);
                app.MapPost("/token", TokenAsync);
            },
        });
    }

    /// <summary>The provider's address, as its ID tokens name it, with no trailing slash.</summary>
    public string Issuer() => _site.Address.GetLeftPart(UriPartial.Authority);

    /// <summary>The query of the last request to the authorization endpoint, as the browser brought it.</summary>
    public IReadOnlyDictionary<string, string> Authorization => _authorization;

    /// <summary>A client of the provider's own, as the browser that follows its redirects.</summary>
    public HttpClient Client => _site.Client;

    public Task StartAsync(CancellationToken cancellationToken) => _site.StartAsync(cancellationToken);

    public async ValueTask DisposeAsync()
    {
        await _site.DisposeAsync();
        _rsa.Dispose();
    }

    private static string Issuer(HttpRequest request) => $"{request.Scheme}://{request.Host}";

    private static Dictionary<string, object> Discovery(string issuer) => new()
    {
        ["issuer"] = issuer,
        ["authorization_endpoint"] = $"{issuer}/authorize",
        ["token_endpoint"] = $"{issuer}/token",
        ["jwks_uri"] = $"{issuer}/jwks",
        ["response_types_supported"] = new[] { "code" },
        ["subject_types_supported"] = new[] { "public" },
        ["id_token_signing_alg_values_supported"] = new[] { SecurityAlgorithms.RsaSha256 },
        ["code_challenge_methods_supported"] = new[] { "S256" },
    };

    private RsaSecurityKey SigningKey() => new(_rsa) { KeyId = KeyId };

    private Ok<Dictionary<string, object>> Keys()
    {
        var key = JsonWebKeyConverter.ConvertFromRSASecurityKey(SigningKey());
        return TypedResults.Ok(new Dictionary<string, object>
        {
            ["keys"] = new[]
            {
                new Dictionary<string, string> { ["kty"] = "RSA", ["use"] = "sig", ["alg"] = SecurityAlgorithms.RsaSha256, ["kid"] = KeyId, ["n"] = key.N, ["e"] = key.E },
            },
        });
    }

    /// <summary>Signs the person in at once, as a provider does for someone already signed in there.</summary>
    private RedirectHttpResult Authorize(HttpRequest request)
    {
        _authorization = request.Query.ToDictionary(pair => pair.Key, pair => pair.Value.ToString(), StringComparer.Ordinal);
        var back = QueryHelpers.AddQueryString(_authorization["redirect_uri"], new Dictionary<string, string?>
        {
            ["code"] = Code,
            ["state"] = _authorization["state"],
        });
        return TypedResults.Redirect(back);
    }

    private async Task<IResult> TokenAsync(HttpRequest request)
    {
        var form = await request.ReadFormAsync(request.HttpContext.RequestAborted);
        var verifier = form["code_verifier"].ToString();
        var challenge = Base64UrlEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        if (form["grant_type"] != "authorization_code" || form["code"] != Code || form["client_id"] != _clientId
            || form["client_secret"] != _clientSecret || form["redirect_uri"] != _authorization["redirect_uri"]
            || challenge != _authorization["code_challenge"])
        {
            return TypedResults.Json(new Dictionary<string, string> { ["error"] = "invalid_grant" }, statusCode: (int)HttpStatusCode.BadRequest);
        }

        var now = _time.GetUtcNow().UtcDateTime;
        var idToken = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer(request),
            Audience = _clientId,
            IssuedAt = now,
            NotBefore = now,
            Expires = now.AddMinutes(5),
            Claims = new Dictionary<string, object>
            {
                ["sub"] = _subject,
                ["name"] = _name,
                ["roles"] = Roles,
                ["nonce"] = _authorization["nonce"],
            },
            SigningCredentials = new SigningCredentials(SigningKey(), SecurityAlgorithms.RsaSha256),
        });
        return TypedResults.Ok(new Dictionary<string, object>
        {
            ["access_token"] = "an-access-token",
            ["token_type"] = "Bearer",
            ["expires_in"] = 300,
            ["id_token"] = idToken,
        });
    }
}
