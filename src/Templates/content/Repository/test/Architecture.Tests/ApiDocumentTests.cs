using Meadowlark.Foundation.Platform;
using Meadowlark.Foundation.Platform.Testing;

namespace Meadowlark.Starling.Architecture.Tests;

public sealed class ApiDocumentTests
{
    private const string Committed = "openapi/starling-api.json";
    private const string Built = "src/Web.Api.Host/obj/starling-api.json";

    private static readonly PhysicalFileSystem FileSystem = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheCommittedApiDocumentDescribesTheApiAsBuilt()
    {
        var root = RepositoryRoot.Path;
        var built = Path.Combine(root, Built);
        Assert.True(FileSystem.Files.Exists(built), $"{Built} is written by building Web.Api.Host; build the solution first.");

        var expected = await FileSystem.Files.ReadTextAsync(built, Token);
        var actual = await FileSystem.Files.ReadTextAsync(Path.Combine(root, Committed), Token);

        // A mismatch means the API changed: scripts/update-api.sh commits the new document and the client's types with it.
        Assert.Equal(expected.ReplaceLineEndings(), actual.ReplaceLineEndings());
    }
}
