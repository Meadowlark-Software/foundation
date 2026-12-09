using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Names the document for the API, not for whichever assembly hosts it, and leaves out its servers, whose address differs
/// on every machine and deployment, so the document kept for the client is the same wherever it is made.
/// </summary>
internal sealed class GeneratedClientDocument : IOpenApiDocumentTransformer
{
    private readonly string _title;

    public GeneratedClientDocument(string title)
    {
        _title = title;
    }

    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Info ??= new OpenApiInfo();
        document.Info.Title = _title;
        document.Servers = null;
        return Task.CompletedTask;
    }
}
