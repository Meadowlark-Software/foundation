using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;

namespace Meadowlark.Foundation.Web.Testing;

/// <summary>
/// Checks that the OpenAPI document an API serves is the one kept in its repository, from which its client's types are
/// generated: when they differ, the served one is written over the kept one and the check fails, so a change to what the
/// API takes or answers fails its test once and shows in review, committed with what made it.
/// </summary>
/// <remarks>
/// Static because it holds only checks, like an assertion library's. The document is compared with its line endings made
/// <c>\n</c> and ending in one, so a checkout that writes <c>\r\n</c> still matches.
/// </remarks>
public static class KeptOpenApiDocument
{
    /// <summary>Where ASP.NET's <c>MapOpenApi</c> serves the <c>v1</c> document.</summary>
    public static readonly Uri DefaultAddress = new("/openapi/v1.json", UriKind.Relative);

    /// <summary>
    /// Asks <paramref name="client"/> for the document at <c>/openapi/v1.json</c>, as <c>MapOpenApi</c> serves it, and
    /// checks it is the one kept at <paramref name="keptPath"/>, writing it there when it is not.
    /// </summary>
    /// <exception cref="OpenApiDocumentChangedException">The served document differs from the kept one, or none was kept.</exception>
    public static Task AssertServedAsync(HttpClient client, string keptPath, CancellationToken cancellationToken) =>
        AssertServedAsync(client, DefaultAddress, keptPath, cancellationToken);

    /// <summary>
    /// Asks <paramref name="client"/> for the document at <paramref name="address"/>, and checks it is the one kept at
    /// <paramref name="keptPath"/>, writing it there when it is not.
    /// </summary>
    /// <exception cref="OpenApiDocumentChangedException">The served document differs from the kept one, or none was kept.</exception>
    /// <exception cref="HttpRequestException">The API did not answer the document with a success.</exception>
    public static async Task AssertServedAsync(HttpClient client, Uri address, string keptPath, CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync(address, cancellationToken);
        response.EnsureSuccessStatusCode();
        await AssertKeptAsync(await response.Content.ReadAsStringAsync(cancellationToken), keptPath, cancellationToken);
    }

    /// <summary>
    /// Makes the document named <paramref name="documentName"/> from <paramref name="services"/>, an app built but not
    /// started, in the OpenAPI version its options give, as <c>MapOpenApi</c> would serve it, and checks it is the one
    /// kept at <paramref name="keptPath"/>, writing it there when it is not. For an app whose host cannot start in a test,
    /// such as one that needs its message bus; the app must have routed its endpoints, as <c>app.UseEndpoints(_ =&gt; { })</c>
    /// does for minimal endpoints.
    /// </summary>
    /// <exception cref="OpenApiDocumentChangedException">The made document differs from the kept one, or none was kept.</exception>
    /// <exception cref="InvalidOperationException">The app has no document by that name, as <c>AddOpenApi</c> registers.</exception>
    public static async Task AssertMadeAsync(IServiceProvider services, string keptPath, CancellationToken cancellationToken, string documentName = "v1")
    {
        var provider = services.GetRequiredKeyedService<IOpenApiDocumentProvider>(documentName);
        var version = services.GetRequiredService<IOptionsMonitor<OpenApiOptions>>().Get(documentName).OpenApiVersion;
        var document = await provider.GetOpenApiDocumentAsync(cancellationToken);
        await AssertKeptAsync(await document.SerializeAsJsonAsync(version, cancellationToken), keptPath, cancellationToken);
    }

    private static async Task AssertKeptAsync(string document, string keptPath, CancellationToken cancellationToken)
    {
        var served = Normalized(document);
        var kept = File.Exists(keptPath) ? Normalized(await File.ReadAllTextAsync(keptPath, cancellationToken)) : null;
        if (kept == served)
        {
            return;
        }

        if (Path.GetDirectoryName(keptPath) is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
        }

        await File.WriteAllTextAsync(keptPath, served, cancellationToken);
        throw new OpenApiDocumentChangedException(keptPath, wasKept: kept is not null);
    }

    private static string Normalized(string document) => document.ReplaceLineEndings("\n").TrimEnd() + "\n";
}
