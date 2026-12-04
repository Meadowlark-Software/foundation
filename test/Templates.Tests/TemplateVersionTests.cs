using System.Xml.Linq;
using Meadowlark.Foundation.Platform;

namespace Meadowlark.Foundation.Templates.Tests;

/// <summary>Keeps what the templates create in step with this repository: its packages, its SDK and its rules.</summary>
public sealed class TemplateVersionTests
{
    private const string SolutionFile = "Foundation.slnx";
    private const string Template = "src/Templates/content/Repository";
    private const string PackagePrefix = "Meadowlark.Foundation.";

    private static readonly PhysicalFileSystem FileSystem = new();

    private static readonly Lazy<string> RepositoryRoot = new(() =>
        FileSystem.FindAncestorContaining(AppContext.BaseDirectory, SolutionFile)
        ?? throw new InvalidOperationException($"No directory above '{AppContext.BaseDirectory}' contains {SolutionFile}."));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task EachFoundationPackageTheTemplateUsesIsAtTheVersionThisRepositoryBuilds()
    {
        var used = (await VersionsAsync($"{Template}/Directory.Packages.props"))
            .Where(package => package.Key.StartsWith(PackagePrefix, StringComparison.Ordinal))
            .ToList();

        Assert.NotEmpty(used);
        foreach (var (package, version) in used)
        {
            var project = Path.Combine(RepositoryRoot.Value, "src", package[PackagePrefix.Length..], $"{package[PackagePrefix.Length..]}.csproj");
            Assert.True(FileSystem.FileExists(project), $"The template uses {package}, which no project under src builds.");
            var built = XDocument.Parse(await FileSystem.ReadAllTextAsync(project, Token)).Descendants("Version").Single().Value;
            Assert.True(built == version, $"The template uses {package} {version}, but this repository builds {built}.");
        }
    }

    [Fact]
    public async Task EachOtherPackageBothUseIsAtTheSameVersion()
    {
        var ours = await VersionsAsync("Directory.Packages.props");
        var shared = (await VersionsAsync($"{Template}/Directory.Packages.props"))
            .Where(package => ours.ContainsKey(package.Key))
            .ToList();

        Assert.Contains(shared, package => package.Key == "xunit.v3");
        foreach (var (package, version) in shared)
        {
            Assert.True(ours[package] == version, $"The template uses {package} {version}, but this repository uses {ours[package]}.");
        }
    }

    [Theory]
    [InlineData("global.json")]
    [InlineData(".editorconfig")]
    [InlineData("test/Directory.Build.props")]
    [InlineData("docs/agents/AGENTS.md")]
    [InlineData("docs/agents/angular.md")]
    [InlineData("docs/agents/commits.md")]
    [InlineData("docs/agents/csharp.md")]
    [InlineData("docs/agents/writing-rules.md")]
    public async Task TheTemplateCarriesThisRepositorysCopyOf(string file) =>
        Assert.Equal(
            await FileSystem.ReadAllTextAsync(Path.Combine(RepositoryRoot.Value, file), Token),
            await FileSystem.ReadAllTextAsync(Path.Combine(RepositoryRoot.Value, Template, file), Token));

    private static async Task<IReadOnlyDictionary<string, string>> VersionsAsync(string file)
    {
        var props = XDocument.Parse(await FileSystem.ReadAllTextAsync(Path.Combine(RepositoryRoot.Value, file), Token));
        return props.Descendants("PackageVersion").ToDictionary(
            package => (string?)package.Attribute("Include") ?? throw new InvalidOperationException($"A PackageVersion in {file} names no package."),
            package => (string?)package.Attribute("Version") ?? throw new InvalidOperationException($"A PackageVersion in {file} has no version."),
            StringComparer.Ordinal);
    }
}
