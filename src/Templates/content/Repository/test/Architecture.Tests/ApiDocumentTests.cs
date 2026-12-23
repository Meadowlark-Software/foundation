using System.Text.Json;
using Meadowlark.Foundation.Platform;
using Meadowlark.Foundation.Platform.Testing;
using Meadowlark.Foundation.Web.Testing;

namespace Meadowlark.Starling.Architecture.Tests;

public sealed class ApiDocumentTests
{
    // Building Web.Api.Host writes the document to its obj folder.
    private static readonly string Built = RepositoryRoot.Combine("src", "Web.Api.Host", "obj", "starling-api.json");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // When the API has changed, the test overwrites the committed document with the new one and fails once.
    // scripts/update-api.sh updates it too, with the client's types.
    [Fact]
    public Task TheCommittedApiDocumentDescribesTheApiAsBuilt() => KeptOpenApiDocument.AssertBuiltAsync(
        Built, RepositoryRoot.Combine("openapi", "starling-api.json"), Token);

    // A slice's own tests map its endpoints themselves, so they pass even when the API leaves the slice out. A slice tags
    // its endpoints with its name.
    [Fact]
    public async Task TheApiMapsTheEndpointsOfEverySlice()
    {
        var files = new PhysicalFileSystem();
        using var document = JsonDocument.Parse(await files.Files.ReadTextAsync(Built, Token));
        var tags = document.RootElement.GetProperty("paths").EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject())
            .Where(operation => operation.Value.ValueKind == JsonValueKind.Object && operation.Value.TryGetProperty("tags", out _))
            .SelectMany(operation => operation.Value.GetProperty("tags").EnumerateArray())
            .Select(tag => tag.GetString())
            .ToHashSet(StringComparer.Ordinal);
        var slices = files.Directories.EnumerateFilesRecursively(RepositoryRoot.Combine("src"), "*.WebApi.csproj")
            .Select(path => Path.GetFileNameWithoutExtension(path)[..^".WebApi".Length])
            .ToList();

        Assert.NotEmpty(slices);
        Assert.All(slices, slice => Assert.True(tags.Contains(slice), $"src/Web.Api.Host/Program.cs does not call api.Map{slice}()."));
    }
}
