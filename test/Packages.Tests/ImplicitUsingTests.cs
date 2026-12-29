using System.Text.RegularExpressions;
using static Meadowlark.Foundation.Tests.Shared.RepositoryFiles;

namespace Meadowlark.Foundation.Packages.Tests;

public sealed partial class ImplicitUsingTests
{
    // Read from the file, since the projects here reference each other's source and so never import it.
    [Fact]
    public async Task EachPackageGivesTheNamespacesOfItsRegistrationMethodsAndNoOther()
    {
        var packagesWithSome = 0;

        // Build has no assembly, and a props file for its settings.
        foreach (var id in RepositoryPackages.NuGetIds.Where(id => id != "Meadowlark.Foundation.Build"))
        {
            var project = Path.Combine(RepositoryRoot, "src", id["Meadowlark.Foundation.".Length..]);
            var props = Path.Combine(project, "build", $"{id}.props");
            var given = FileSystem.Files.Exists(props)
                ? (await ReadProjectAsync(props)).Descendants("Using").Select(item => item.Attribute("Include")?.Value ?? "").ToList()
                : [];

            Assert.Equal(await ReadRegistrationNamespacesAsync(project), given);
            packagesWithSome += given.Count > 0 ? 1 : 0;
        }

        Assert.NotEqual(0, packagesWithSome);
    }

    private static async Task<IReadOnlyList<string>> ReadRegistrationNamespacesAsync(string project)
    {
        var namespaces = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var declarations in FileSystem.Directories.EnumerateFiles(project, "PublicAPI.*.txt"))
        {
            namespaces.UnionWith(RegistrationNamespace().Matches(await FileSystem.Files.ReadTextAsync(declarations, Token)).Select(match => match.Groups[1].Value));
        }

        return [.. namespaces];
    }

    [GeneratedRegex(@"^static (Meadowlark\.Foundation\.[A-Za-z.]*DependencyInjection)\.", RegexOptions.CultureInvariant | RegexOptions.Multiline)]
    private static partial Regex RegistrationNamespace();
}
