using Microsoft.AspNetCore.OpenApi;

namespace Meadowlark.Foundation.Web;

// Static because extension methods must be.

/// <summary>Provides extension methods that document the package's behavior in the OpenAPI document.</summary>
public static class OpenApiOptionsExtensions
{
    /// <summary>
    /// Documents the <c>Retry-After</c> header and the problem body on each operation that declares a 429 response.
    /// </summary>
    /// <param name="options">The OpenAPI options.</param>
    /// <returns>The <paramref name="options"/>, for chaining.</returns>
    /// <remarks>
    /// Declare the 429 with <c>.ProducesProblem(StatusCodes.Status429TooManyRequests)</c>, such as on the API's group. An
    /// operation that declares none is unchanged.
    /// </remarks>
    public static OpenApiOptions AddTooManyRequestsDocumentation(this OpenApiOptions options) =>
        options.AddOperationTransformer<TooManyRequestsDocumentation>();

    /// <summary>
    /// Adapts the document for clients generated from it: each property whose C# type cannot be null is required, the title
    /// is <paramref name="title"/>, and no servers are listed.
    /// </summary>
    /// <param name="options">The OpenAPI options.</param>
    /// <param name="title">The document's title, such as <c>Orders API</c>.</param>
    /// <returns>The <paramref name="options"/>, for chaining.</returns>
    /// <exception cref="ArgumentException"><paramref name="title"/> is empty or white space.</exception>
    /// <remarks>
    /// Servers are omitted because their addresses differ on every machine. Required properties follow C# nullability,
    /// which holds only while the API writes every property, nulls included, as the web defaults do. A property that may
    /// be omitted when writing, such as with <c>[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]</c> or a
    /// <c>DefaultIgnoreCondition</c>, is not made required.
    /// </remarks>
    public static OpenApiOptions FitForGeneratedClients(this OpenApiOptions options, string title)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        options.AddDocumentTransformer(new GeneratedClientDocument(title));
        return options.AddSchemaTransformer<GeneratedClientSchemas>();
    }
}
