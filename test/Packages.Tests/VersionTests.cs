using static Meadowlark.Foundation.Tests.Shared.RepositoryFiles;

namespace Meadowlark.Foundation.Packages.Tests;

public sealed class VersionTests
{
    private const string NpmScope = "@meadowlark-software/";

    private static readonly string[] DependencySections = ["dependencies", "peerDependencies"];

    [Fact]
    public void ThePackagesIncludeBothKinds()
    {
        Assert.Contains("Meadowlark.Foundation.Build", RepositoryPackages.NuGetIds);
        Assert.DoesNotContain("Meadowlark.Foundation.Build.Analyzers", RepositoryPackages.NuGetIds);
        Assert.Contains(RepositoryPackages.NpmManifests, manifest => manifest.EndsWith(Path.Combine("projects", "angular", "package.json"), StringComparison.Ordinal));
    }

    [Fact]
    public async Task NoProjectSetsAVersionOfItsOwn()
    {
        foreach (var project in FileSystem.Directories.EnumerateFilesRecursively(Path.Combine(RepositoryRoot, "src"), "*.csproj"))
        {
            var own = (await ReadProjectAsync(project)).Descendants("Version").SingleOrDefault()?.Value;
            Assert.True(own is null, $"{project} sets its own version, {own}. Remove it; Directory.Build.props sets it for every package.");
        }
    }

    [Fact]
    public async Task EachNpmPackageAndItsDependenciesOnTheOthersAreAtTheSharedVersion()
    {
        var version = await ReadSharedVersionAsync();

        foreach (var manifest in RepositoryPackages.NpmManifests)
        {
            using var json = await RepositoryPackages.ReadManifestAsync(manifest);
            var root = json.RootElement;
            Assert.True(root.GetProperty("version").GetString() == version, $"{manifest} is at {root.GetProperty("version")}, not the shared {version}.");

            foreach (var section in DependencySections.Where(name => root.TryGetProperty(name, out _)))
            {
                foreach (var dependency in root.GetProperty(section).EnumerateObject().Where(dependency => dependency.Name.StartsWith(NpmScope, StringComparison.Ordinal)))
                {
                    Assert.True(dependency.Value.GetString() == version, $"{manifest} depends on {dependency.Name} {dependency.Value}, not the shared {version}.");
                }
            }
        }
    }
}
