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
}
