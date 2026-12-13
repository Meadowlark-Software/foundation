using System.Xml.Linq;
using static Meadowlark.Foundation.Tests.Shared.RepositoryFiles;

namespace Meadowlark.Foundation.Templates.Tests;

public sealed class TemplateVersionTests
{
    private const string Template = "src/Templates/content/Repository";
    private const string PackagePrefix = "Meadowlark.Foundation.";

    [Fact]
    public async Task EachFoundationPackageTheTemplateUsesIsAtTheVersionThisRepositoryBuilds()
    {
        var props = XDocument.Parse(await FileSystem.Files.ReadTextAsync(Path.Combine(RepositoryRoot, Template, "Directory.Packages.props"), Token));
        var used = (await VersionsAsync($"{Template}/Directory.Packages.props"))
            .Where(package => package.Key.StartsWith(PackagePrefix, StringComparison.Ordinal))
            .ToList();
        var version = props.Descendants("MeadowlarkFoundationVersion").Single().Value;

        Assert.NotEmpty(used);
        Assert.Equal(await ReadSharedVersionAsync(), version);
        foreach (var (package, pinned) in used)
        {
            var name = package[PackagePrefix.Length..];
            Assert.True(FileSystem.Files.Exists(Path.Combine(RepositoryRoot, "src", name, $"{name}.csproj")), $"The template uses {package}, which no project under src builds.");
            Assert.True(pinned == "$(MeadowlarkFoundationVersion)", $"The template pins {package} at {pinned}, not at $(MeadowlarkFoundationVersion).");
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
    [InlineData("docs/agents/typescript.md")]
    [InlineData("docs/agents/writing-rules.md")]
    public async Task TheTemplateCarriesThisRepositorysCopyOf(string file) =>
        Assert.Equal(
            await FileSystem.Files.ReadTextAsync(Path.Combine(RepositoryRoot, file), Token),
            await FileSystem.Files.ReadTextAsync(Path.Combine(RepositoryRoot, Template, file), Token));

    private static async Task<IReadOnlyDictionary<string, string>> VersionsAsync(string file)
    {
        var props = XDocument.Parse(await FileSystem.Files.ReadTextAsync(Path.Combine(RepositoryRoot, file), Token));
        return props.Descendants("PackageVersion").ToDictionary(
            package => (string?)package.Attribute("Include") ?? throw new InvalidOperationException($"A PackageVersion in {file} names no package."),
            package => (string?)package.Attribute("Version") ?? throw new InvalidOperationException($"A PackageVersion in {file} has no version."),
            StringComparer.Ordinal);
    }
}
