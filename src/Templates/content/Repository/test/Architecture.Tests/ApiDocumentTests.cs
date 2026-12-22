using Meadowlark.Foundation.Platform.Testing;
using Meadowlark.Foundation.Web.Testing;

namespace Meadowlark.Starling.Architecture.Tests;

public sealed class ApiDocumentTests
{
    // Building Web.Api.Host writes the document in its obj folder. When the API has changed, the test writes the new
    // document over the committed one and fails once; scripts/update-api.sh does so too, and makes the client's types.
    [Fact]
    public Task TheCommittedApiDocumentDescribesTheApiAsBuilt() => KeptOpenApiDocument.AssertBuiltAsync(
        RepositoryRoot.Combine("src", "Web.Api.Host", "obj", "starling-api.json"),
        RepositoryRoot.Combine("openapi", "starling-api.json"),
        TestContext.Current.CancellationToken);
}
