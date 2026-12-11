using System.Text.Json;
using static Meadowlark.Foundation.Tests.Shared.RepositoryFiles;

namespace Meadowlark.Foundation.Packages.Tests;

public sealed class ChangelogTests
{
    // Every project under src is a package except Build.Analyzers and Build.CodeFixes, which ship inside the Build package.
    public static TheoryData<string> Packages => new(
        FileSystem.GetDirectories(Path.Combine(RepositoryRoot, "src"), "*", recursive: false)
            .Where(directory => Path.GetFileName(directory) is not ("Build.Analyzers" or "Build.CodeFixes"))
            .Concat(FileSystem.GetDirectories(Path.Combine(RepositoryRoot, "angular", "projects"), "*", recursive: false))
            .Select(directory => Path.GetRelativePath(RepositoryRoot, directory).Replace('\\', '/'))
            .Order(StringComparer.Ordinal));

    [Fact]
    public void ThePackagesIncludeBothKinds()
    {
        var packages = Packages.Select(row => row.Data).ToList();

        Assert.Contains("src/Build", packages);
        Assert.Contains("angular/projects/angular", packages);
        Assert.DoesNotContain("src/Build.Analyzers", packages);
        Assert.DoesNotContain("src/Build.CodeFixes", packages);
    }

    [Theory]
    [MemberData(nameof(Packages))]
    public async Task EachPackageHasUnreleasedFollowedByItsLastReleasedVersion(string package)
    {
        var changelog = await ReadChangelogAsync(package);

        Assert.True(changelog.Headings.Count > 0 && changelog.Headings[0] == "## Unreleased", $"{package}/{Changelog.FileName} does not start its sections with '## Unreleased'.");

        // A package never released has no version yet; its first release gives the Unreleased entries one.
        Assert.True(
            changelog.LastReleased is not null || changelog.UnreleasedLines.Count > 0,
            $"{package}/{Changelog.FileName} has no '## <version>' heading after Unreleased, and no Unreleased entries for a first release.");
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

        if (changelog.UnreleasedLines.Count > 0)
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
        var project = Path.Combine(RepositoryRoot, package, $"{Path.GetFileName(package)}.csproj");
        if (!FileSystem.FileExists(project))
        {
            return;
        }

        var baseline = (await ReadProjectAsync(project)).Descendants("PackageValidationBaselineVersion").SingleOrDefault()?.Value;
        var changelog = await ReadChangelogAsync(package);

        Assert.True(baseline == changelog.LastReleased, $"{package} compares with {baseline}, but its changelog last released {changelog.LastReleased}.");
    }

    private static async Task<Changelog> ReadChangelogAsync(string package)
    {
        var path = Path.Combine(RepositoryRoot, package, Changelog.FileName);
        Assert.True(FileSystem.FileExists(path), $"{package} has no {Changelog.FileName}.");
        return Changelog.Parse(await FileSystem.ReadAllTextAsync(path, Token));
    }

    private static async Task<string> VersionAsync(string package)
    {
        var project = Path.Combine(RepositoryRoot, package, $"{Path.GetFileName(package)}.csproj");
        if (FileSystem.FileExists(project))
        {
            return await ReadVersionAsync(project);
        }

        using var manifest = JsonDocument.Parse(await FileSystem.ReadAllTextAsync(Path.Combine(RepositoryRoot, package, "package.json"), Token));
        return manifest.RootElement.GetProperty("version").GetString()
            ?? throw new InvalidOperationException($"{package}/package.json has no version.");
    }
}
