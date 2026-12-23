using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.WebUtilities;

namespace Meadowlark.Foundation.Web.SignIn.Native;

/// <summary>Represents an OpenID Connect provider at which one person is always signed in.</summary>
/// <remarks>It writes its JSON by hand, so that it does not use the app's JSON context or a reflection-based serializer.</remarks>
internal sealed class FakeProvider : IAsyncDisposable
{
    private readonly RSA _rsa = RSA.Create(2048);
    private readonly WebApplication _app;
    private readonly string _email;
    private string _nonce = string.Empty;

    public FakeProvider(string email, TimeProvider time)
    {
        _email = email;
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        _app = builder.Build();
        _app.MapGet("/.well-known/openid-configuration", () => Json(
            $$"""{"issuer":"{{Issuer}}","authorization_endpoint":"{{Issuer}}/authorize","token_endpoint":"{{Issuer}}/token","jwks_uri":"{{Issuer}}/jwks"}"""));
        _app.MapGet("/jwks", () => Json(Keys()));
        _app.MapGet("/authorize", (string redirect_uri, string state, string nonce) =>
        {
            _nonce = nonce;
            return TypedResults.Redirect(QueryHelpers.AddQueryString(redirect_uri, new Dictionary<string, string?> { ["code"] = "a-code", ["state"] = state }));
        });
        _app.MapPost("/token", () => Json($$"""{"access_token":"a-token","token_type":"Bearer","expires_in":300,"id_token":"{{IdToken(time.GetUtcNow())}}"}"""));
    }

    public string Issuer => _app.Urls.First();

    public Task StartAsync(CancellationToken cancellationToken) => _app.StartAsync(cancellationToken);

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        _rsa.Dispose();
    }

    private static ContentHttpResult Json(string json) => TypedResults.Text(json, "application/json");

    private static string Encoded(string json) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(json));

    private string Keys()
    {
        var key = _rsa.ExportParameters(includePrivateParameters: false);
        return $$"""{"keys":[{"kty":"RSA","use":"sig","alg":"RS256","kid":"k","n":"{{WebEncoders.Base64UrlEncode(key.Modulus ?? [])}}","e":"{{WebEncoders.Base64UrlEncode(key.Exponent ?? [])}}"}]}""";
    }

    private string IdToken(DateTimeOffset now)
    {
        var issued = now.ToUnixTimeSeconds();
        var header = Encoded("""{"alg":"RS256","typ":"JWT","kid":"k"}""");
        var claims = Encoded(
            $$"""{"iss":"{{Issuer}}","aud":"orders-client","iat":{{issued}},"nbf":{{issued}},"exp":{{issued + 300}},"nonce":"{{_nonce}}","sub":"248289761001","name":"Ada Lovelace","email":"{{_email}}","email_verified":true}""");
        var signature = _rsa.SignData(Encoding.ASCII.GetBytes($"{header}.{claims}"), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return $"{header}.{claims}.{WebEncoders.Base64UrlEncode(signature)}";
    }
}
