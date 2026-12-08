using HttpJsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Says in the OpenAPI document what a 429 the rate limits answer carries: <c>Retry-After</c>, and a problem, on each
/// operation that declares a 429, such as with <c>.ProducesProblem(StatusCodes.Status429TooManyRequests)</c>.
/// </summary>
/// <remarks>
/// It documents only the 429s an operation declares, since every request may be refused and the document would
/// otherwise say so on every operation; a group's <c>ProducesProblem</c> declares it for all of the group's.
/// </remarks>
internal sealed class TooManyRequestsDocumentation : IOpenApiOperationTransformer
{
    internal const string RetryAfterHeader = "Retry-After";

    internal const string ProblemType = "application/problem+json";

    public async Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        if (operation.Responses?.TryGetValue("429", out var refused) is not true || refused is not OpenApiResponse response)
        {
            return;
        }

        response.Headers ??= new Dictionary<string, IOpenApiHeader>(StringComparer.Ordinal);
        response.Headers[RetryAfterHeader] = new OpenApiHeader
        {
            Description = "Seconds to wait before asking again, as the problem's retryAfterSeconds says; absent when the limit was on requests at once.",
            Schema = new OpenApiSchema { Type = JsonSchemaType.Integer },
        };

        response.Content ??= new Dictionary<string, IOpenApiMediaType>(StringComparer.Ordinal);
        if (!response.Content.ContainsKey(ProblemType))
        {
            response.Content[ProblemType] = new OpenApiMediaType { Schema = await ProblemSchemaAsync(context, cancellationToken).ConfigureAwait(false) };
        }
    }

    /// <summary>
    /// A reference to the problem's schema among the document's components, under the id the document's
    /// <see cref="OpenApiOptions.CreateSchemaReferenceId"/> gives it, as ASP.NET does for its own problems, and added there
    /// if no operation has; the schema itself where that id is null, which inlines it.
    /// </summary>
    private static async Task<IOpenApiSchema> ProblemSchemaAsync(OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        var schema = await context.GetOrCreateSchemaAsync(typeof(ProblemDetails), parameterDescription: null, cancellationToken).ConfigureAwait(false);
        var options = context.ApplicationServices.GetRequiredService<IOptionsMonitor<OpenApiOptions>>().Get(context.DocumentName);
        var json = context.ApplicationServices.GetRequiredService<IOptions<HttpJsonOptions>>().Value.SerializerOptions;
        if (context.Document is not { } document || options.CreateSchemaReferenceId(json.GetTypeInfo<ProblemDetails>()) is not { } id)
        {
            return schema;
        }

        if (document.Components?.Schemas?.ContainsKey(id) is not true)
        {
            document.AddComponent(id, schema);
        }

        return new OpenApiSchemaReference(id, document);
    }
}
