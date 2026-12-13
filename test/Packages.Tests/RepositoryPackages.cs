using System.Text.Json;
using static Meadowlark.Foundation.Tests.Shared.RepositoryFiles;

namespace Meadowlark.Foundation.Packages.Tests;

// Static because it holds only helpers that read the repository's files.
internal static class RepositoryPackages
{
    private const string NuGetPrefix = "Meadowlark.Foundation.";

    // Every project under src is a package except Build.Analyzers and Build.CodeFixes, which ship inside the Build package.
    public static IReadOnlyList<string> NuGetIds =>
        FileSystem.Directories.EnumerateDirectories(Path.Combine(RepositoryRoot, "src"))
            .Select(Path.GetFileName)
            .Where(name => name is not ("Build.Analyzers" or "Build.CodeFixes"))
            .Select(name => NuGetPrefix + name)
            .Order(StringComparer.Ordinal)
            .ToList();

    public static IReadOnlyList<string> NpmManifests =>
        FileSystem.Directories.EnumerateFilesRecursively(Path.Combine(RepositoryRoot, "angular", "projects"), "package.json")
            .Where(manifest => Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(manifest))) == "projects")
            .Order(StringComparer.Ordinal)
            .ToList();

    public static async Task<IReadOnlySet<string>> ReadIdsAsync()
    {
        var ids = new HashSet<string>(NuGetIds, StringComparer.Ordinal);
        foreach (var manifest in NpmManifests)
        {
            using var json = await ReadManifestAsync(manifest);
            ids.Add(json.RootElement.GetProperty("name").GetString() ?? throw new InvalidOperationException($"{manifest} has no name."));
        }

        return ids;
    }

    public static async Task<JsonDocument> ReadManifestAsync(string manifest) =>
        JsonDocument.Parse(await FileSystem.Files.ReadTextAsync(manifest, Token));
}
