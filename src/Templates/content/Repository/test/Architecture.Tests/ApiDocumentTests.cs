using Meadowlark.Foundation.Platform.Testing;
using Meadowlark.Foundation.Web.Testing;

namespace Meadowlark.Starling.Architecture.Tests;

public sealed class ApiDocumentTests
{
    // Building Web.Api.Host writes the document to its obj folder. When the API has changed, the test overwrites the
    // committed document with the new one and fails once. scripts/update-api.sh updates it too, with the client's types.
    [Fact]
    public Task TheCommittedApiDocumentDescribesTheApiAsBuilt() => KeptOpenApiDocument.AssertBuiltAsync(
        RepositoryRoot.Combine("src", "Web.Api.Host", "obj", "starling-api.json"),
        RepositoryRoot.Combine("openapi", "starling-api.json"),
        TestContext.Current.CancellationToken);
}
