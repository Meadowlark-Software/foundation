using System.Text.Json;
using System.Xml.Linq;
using Meadowlark.Foundation.Platform;

namespace Meadowlark.Foundation.Packages.Tests;

public sealed class ChangelogTests
{
    private const string SolutionFile = "Foundation.slnx";

    private static readonly PhysicalFileSystem FileSystem = new();

    private static readonly Lazy<string> RepositoryRoot = new(() =>
        FileSystem.FindAncestorContaining(AppContext.BaseDirectory, SolutionFile)
        ?? throw new InvalidOperationException($"No directory above '{AppContext.BaseDirectory}' contains {SolutionFile}."));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // Every project under src is a package except Build.Analyzers, which ships inside the Build package.
    public static TheoryData<string> Packages => new(
        FileSystem.GetDirectories(Path.Combine(RepositoryRoot.Value, "src"), "*", recursive: false)
            .Where(directory => Path.GetFileName(directory) != "Build.Analyzers")
            .Concat(FileSystem.GetDirectories(Path.Combine(RepositoryRoot.Value, "angular", "projects"), "*", recursive: false))
            .Select(directory => Path.GetRelativePath(RepositoryRoot.Value, directory).Replace('\\', '/'))
            .Order(StringComparer.Ordinal));

    [Fact]
    public void ThePackagesIncludeBothKinds()
    {
        var packages = Packages.Select(row => row.Data).ToList();

        Assert.Contains("src/Build", packages);
        Assert.Contains("angular/projects/angular", packages);
        Assert.DoesNotContain("src/Build.Analyzers", packages);
    }

    [Theory]
    [MemberData(nameof(Packages))]
    public async Task EachPackageHasUnreleasedFollowedByItsLastReleasedVersion(string package)
    {
        var changelog = await ReadChangelogAsync(package);

        Assert.True(changelog.Headings.Count > 0 && changelog.Headings[0] == "## Unreleased", $"{package}/{Changelog.FileName} does not start its sections with '## Unreleased'.");
        Assert.True(changelog.LastReleased is not null, $"{package}/{Changelog.FileName} has no '## <version>' heading after Unreleased.");
    }

    [Theory]
    [MemberData(nameof(Packages))]
    public async Task EachUnreleasedEntryStartsWithItsKind(string package)
    {
        var changelog = await ReadChangelogAsync(package);

        Assert.All(changelog.Entries, line => Assert.True(
            Changelog.IsEntry(line),
            $"'{line}' in {package}/{Changelog.FileName} is not '- **Added**', '**Changed**', '**Fixed**', '**Removed**' or '**Upgrading**' followed by text."));
    }

    [Theory]
    [MemberData(nameof(Packages))]
    public async Task APackageHasUnreleasedEntriesExactlyWhenItsVersionIsPastItsLastRelease(string package)
    {
        var changelog = await ReadChangelogAsync(package);
        var version = await VersionAsync(package);

        if (changelog.Unreleased.Count > 0)
        {
            Assert.True(version != changelog.LastReleased, $"{package} has Unreleased entries but is still at its released version {version}; raise its version.");
        }
        else
        {
            Assert.True(version == changelog.LastReleased, $"{package} is at {version}, past its last release {changelog.LastReleased}, but has no Unreleased entries.");
        }
    }

    [Theory]
    [MemberData(nameof(Packages))]
    public async Task ANuGetPackageComparesWithTheVersionItsChangelogLastReleased(string package)
    {
        var project = Path.Combine(RepositoryRoot.Value, package, $"{Path.GetFileName(package)}.csproj");
        if (!FileSystem.FileExists(project))
        {
            return;
        }

        var baseline = (await ProjectAsync(project)).Descendants("PackageValidationBaselineVersion").SingleOrDefault()?.Value;
        var changelog = await ReadChangelogAsync(package);

        Assert.True(baseline == changelog.LastReleased, $"{package} compares with {baseline}, but its changelog last released {changelog.LastReleased}.");
    }

    private static async Task<Changelog> ReadChangelogAsync(string package)
    {
        var path = Path.Combine(RepositoryRoot.Value, package, Changelog.FileName);
        Assert.True(FileSystem.FileExists(path), $"{package} has no {Changelog.FileName}.");
        return Changelog.Parse(await FileSystem.ReadAllTextAsync(path, Token));
    }

    private static async Task<string> VersionAsync(string package)
    {
        var project = Path.Combine(RepositoryRoot.Value, package, $"{Path.GetFileName(package)}.csproj");
        if (FileSystem.FileExists(project))
        {
            return (await ProjectAsync(project)).Descendants("Version").Single().Value;
        }

        using var manifest = JsonDocument.Parse(await FileSystem.ReadAllTextAsync(Path.Combine(RepositoryRoot.Value, package, "package.json"), Token));
        return manifest.RootElement.GetProperty("version").GetString()
            ?? throw new InvalidOperationException($"{package}/package.json has no version.");
    }

    private static async Task<XDocument> ProjectAsync(string project) =>
        XDocument.Parse(await FileSystem.ReadAllTextAsync(project, Token));
}
