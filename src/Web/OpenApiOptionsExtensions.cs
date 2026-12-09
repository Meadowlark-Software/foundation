using Microsoft.AspNetCore.OpenApi;

namespace Meadowlark.Foundation.Web;

/// <summary>Says in the OpenAPI document what the package's answers carry.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class OpenApiOptionsExtensions
{
    /// <summary>
    /// Documents, on each operation that declares a 429, such as with
    /// <c>.ProducesProblem(StatusCodes.Status429TooManyRequests)</c> on the API's group, the <c>Retry-After</c> header the
    /// rate limits send, and the problem the answer is, if the operation did not say: <c>builder.Services.AddOpenApi(options
    /// =&gt; options.AddTooManyRequestsDocumentation())</c>.
    /// </summary>
    public static OpenApiOptions AddTooManyRequestsDocumentation(this OpenApiOptions options) =>
        options.AddOperationTransformer<TooManyRequestsDocumentation>();

    /// <summary>
    /// Fits the document for a client whose types are generated from it, as it is kept in the repository:
    /// <c>builder.Services.AddOpenApi(options =&gt; options.FitForGeneratedClients("Orders API"))</c>. A number is
    /// documented as a number, not as a number or a string, as the web defaults would read it; each property whose C# type
    /// cannot be null is required, since the API always writes it; the document's title is <paramref name="title"/>; and it
    /// lists no servers, whose address differs on every machine and deployment.
    /// </summary>
    /// <remarks>
    /// Required follows the C# type's nullability, so it holds only while the API writes every property, nulls included,
    /// as the web defaults do. A property the JSON options may leave out when writing, such as one with
    /// <c>[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]</c> or under a <c>DefaultIgnoreCondition</c>, is
    /// not made required.
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="title"/> is empty or white space.</exception>
    public static OpenApiOptions FitForGeneratedClients(this OpenApiOptions options, string title)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        options.AddDocumentTransformer(new GeneratedClientDocument(title));
        return options.AddSchemaTransformer<GeneratedClientSchemas>();
    }
}
