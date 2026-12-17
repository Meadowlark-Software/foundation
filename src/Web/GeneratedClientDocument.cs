using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Sets the document's title and removes its servers, so the document is the same on every machine.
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
        document.Info.Title = _title;
        document.Servers = null;
        return Task.CompletedTask;
    }
}
