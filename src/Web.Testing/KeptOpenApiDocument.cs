using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;

namespace Meadowlark.Foundation.Web.Testing;

// Static because it holds only assertions, as an assertion library does.

/// <summary>
/// Provides assertions that the OpenAPI document an API serves matches the one kept in its repository, from which its
/// client's types are generated.
/// </summary>
/// <remarks>
/// <para>
/// If they differ, the served document overwrites the kept one and the assertion fails. A change to the API therefore
/// fails its test once and shows in review.
/// </para>
/// <para>
/// Differences in line endings and in whitespace at the end of the document are ignored.
/// </para>
/// </remarks>
public static class KeptOpenApiDocument
{
    /// <summary>Represents the address where ASP.NET's <c>MapOpenApi</c> serves the <c>v1</c> document.</summary>
    public static readonly Uri DefaultAddress = new("/openapi/v1.json", UriKind.Relative);

    /// <summary>
    /// Asserts that the document served at <see cref="DefaultAddress"/> matches the one at <paramref name="keptPath"/>,
    /// and writes it there if it does not.
    /// </summary>
    /// <param name="client">The client to request the document with.</param>
    /// <param name="keptPath">The path of the kept document.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="OpenApiDocumentChangedException">The served document differs from the kept one, or none was kept.</exception>
    /// <exception cref="HttpRequestException">The response does not have a success status code.</exception>
    public static Task AssertServedAsync(HttpClient client, string keptPath, CancellationToken cancellationToken) =>
        AssertServedAsync(client, DefaultAddress, keptPath, cancellationToken);

    /// <summary>
    /// Asserts that the document served at <paramref name="address"/> matches the one at <paramref name="keptPath"/>,
    /// and writes it there if it does not.
    /// </summary>
    /// <param name="client">The client to request the document with.</param>
    /// <param name="address">The address of the served document.</param>
    /// <param name="keptPath">The path of the kept document.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="OpenApiDocumentChangedException">The served document differs from the kept one, or none was kept.</exception>
    /// <exception cref="HttpRequestException">The response does not have a success status code.</exception>
    public static async Task AssertServedAsync(HttpClient client, Uri address, string keptPath, CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync(address, cancellationToken);
        response.EnsureSuccessStatusCode();
        await AssertKeptAsync(await response.Content.ReadAsStringAsync(cancellationToken), keptPath, cancellationToken);
    }

    /// <summary>
    /// Asserts that the document generated from an app that is built but not started matches the one at
    /// <paramref name="keptPath"/>, and writes it there if it does not.
    /// </summary>
    /// <param name="services">The services of the built app.</param>
    /// <param name="keptPath">The path of the kept document.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <param name="documentName">The name of the document, as registered with <c>AddOpenApi</c>. The default is <c>v1</c>.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="OpenApiDocumentChangedException">The generated document differs from the kept one, or none was kept.</exception>
    /// <exception cref="InvalidOperationException">The app has no document named <paramref name="documentName"/>.</exception>
    /// <remarks>
    /// Use this method for an app whose host cannot start in a test, such as one that needs its message bus. The document
    /// is generated in the OpenAPI version its options specify, as <c>MapOpenApi</c> would serve it. The app must have
    /// routed its endpoints, as <c>app.UseEndpoints(_ =&gt; { })</c> does for minimal endpoints.
    /// </remarks>
    public static async Task AssertMadeAsync(IServiceProvider services, string keptPath, CancellationToken cancellationToken, string documentName = "v1")
    {
        var provider = services.GetRequiredKeyedService<IOpenApiDocumentProvider>(documentName);
        var version = services.GetRequiredService<IOptionsMonitor<OpenApiOptions>>().Get(documentName).OpenApiVersion;
        var document = await provider.GetOpenApiDocumentAsync(cancellationToken);
        await AssertKeptAsync(await document.SerializeAsJsonAsync(version, cancellationToken), keptPath, cancellationToken);
    }

    /// <summary>
    /// Asserts that the document the API's build wrote at <paramref name="builtPath"/> matches the one at
    /// <paramref name="keptPath"/>, and writes it there if it does not.
    /// </summary>
    /// <param name="builtPath">The path of the document the build wrote.</param>
    /// <param name="keptPath">The path of the kept document.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="OpenApiDocumentChangedException">The built document differs from the kept one, or none was kept.</exception>
    /// <exception cref="FileNotFoundException">The build wrote no document at <paramref name="builtPath"/>.</exception>
    /// <remarks>
    /// Use this method for an API whose project writes its document at build time, with the
    /// <c>Microsoft.Extensions.ApiDescription.Server</c> package. The test needs no host, but the document is only as recent
    /// as the API's last build.
    /// </remarks>
    public static async Task AssertBuiltAsync(string builtPath, string keptPath, CancellationToken cancellationToken)
    {
        if (!File.Exists(builtPath))
        {
            throw new FileNotFoundException($"No OpenAPI document exists at '{builtPath}'. Build the API first.", builtPath);
        }

        await AssertKeptAsync(await File.ReadAllTextAsync(builtPath, cancellationToken), keptPath, cancellationToken);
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
