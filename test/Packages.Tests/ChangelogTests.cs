using static Meadowlark.Foundation.Tests.Shared.RepositoryFiles;

namespace Meadowlark.Foundation.Packages.Tests;

public sealed class ChangelogTests
{
    [Fact]
    public async Task TheChangelogStartsItsSectionsWithUnreleased()
    {
        var changelog = await ReadChangelogAsync();

        Assert.True(changelog.Headings.Count > 0 && changelog.Headings[0] == "## Unreleased", $"{Changelog.FileName} does not start its sections with '## Unreleased'.");
    }

    [Fact]
    public async Task EachUnreleasedEntryStartsWithItsKind()
    {
        var changelog = await ReadChangelogAsync();

        Assert.All(changelog.Entries, line => Assert.True(
            Changelog.IsEntry(line),
            $"'{line}' in {Changelog.FileName} does not start with '- **Added**', '- **Changed**', '- **Fixed**', '- **Removed**', or '- **Upgrading**', followed by text."));
    }

    [Fact]
    public async Task EachUnreleasedEntryIsUnderAPackagesHeading()
    {
        var changelog = await ReadChangelogAsync();
        var packages = await RepositoryPackages.ReadIdsAsync();

        Assert.False(changelog.HasEntryOutsideAPackage, $"{Changelog.FileName} has Unreleased entries before the first '### <package>' heading.");
        Assert.All(changelog.UnreleasedPackages, heading => Assert.True(
            heading == Changelog.EveryPackage || packages.Contains(heading),
            $"'### {heading}' in {Changelog.FileName} names no package. Use a package's ID or '{Changelog.EveryPackage}'."));
    }

    [Fact]
    public async Task UnreleasedHasEntriesExactlyWhenTheVersionIsPastTheLastRelease()
    {
        var changelog = await ReadChangelogAsync();
        var version = await ReadSharedVersionAsync();

        if (changelog.UnreleasedLines.Count > 0)
        {
            Assert.True(version != changelog.LastReleased, $"{Changelog.FileName} has Unreleased entries, but {version} is already released. Raise the version.");
        }
        else
        {
            Assert.True(version == changelog.LastReleased, $"The version is {version} and the last release is {changelog.LastReleased}, but {Changelog.FileName} has no Unreleased entries.");
        }
    }

    [Fact]
    public async Task OnceReleasedAtTheSharedVersionEveryPackageComparesWithThatRelease()
    {
        var changelog = await ReadChangelogAsync();
        if (changelog.LastReleased is null)
        {
            return;
        }

        var shared = (await ReadProjectAsync(Path.Combine(RepositoryRoot, "Directory.Build.props")))
            .Descendants("PackageValidationBaselineVersion").SingleOrDefault()?.Value;
        Assert.True(shared == changelog.LastReleased, $"The baseline version in Directory.Build.props is {shared}, but the last release in {Changelog.FileName} is {changelog.LastReleased}.");

        foreach (var project in FileSystem.Directories.EnumerateFilesRecursively(Path.Combine(RepositoryRoot, "src"), "*.csproj"))
        {
            var own = (await ReadProjectAsync(project)).Descendants("PackageValidationBaselineVersion").SingleOrDefault()?.Value;
            Assert.True(own is null, $"{project} sets its own baseline version, {own}. Remove it; Directory.Build.props sets it for every package.");
        }
    }

    private static async Task<Changelog> ReadChangelogAsync() =>
        Changelog.Parse(await FileSystem.Files.ReadTextAsync(Path.Combine(RepositoryRoot, Changelog.FileName), Token));
}
