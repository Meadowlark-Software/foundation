using System.Text.RegularExpressions;
using static Meadowlark.Foundation.Tests.Shared.RepositoryFiles;

namespace Meadowlark.Foundation.Packages.Tests;

public sealed partial class FindingTests
{
    [Fact]
    public async Task EachNameTheIndexSendsAReaderToIsPublic()
    {
        var index = await FileSystem.Files.ReadTextAsync(Path.Combine(RepositoryRoot, "docs", "finding.md"), Token);
        var names = index.Split('\n')
            .Where(line => line.StartsWith("| ", StringComparison.Ordinal))
            .SelectMany(line => CodeName().Matches(line.Split('|')[2]))
            .Select(match => match.Groups[1].Value)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var declared = await PublicNamesAsync();

        Assert.NotEmpty(names);
        Assert.All(names, name => Assert.True(declared.Contains(name), $"docs/finding.md names {name}, which no package declares."));
    }

    private static async Task<IReadOnlySet<string>> PublicNamesAsync()
    {
        var files = FileSystem.Directories.EnumerateFilesRecursively(Path.Combine(RepositoryRoot, "src"), "PublicAPI.*.txt")
            .Concat(FileSystem.Directories.EnumerateFilesRecursively(Path.Combine(RepositoryRoot, "angular", "projects", "angular", "api"), "*.api.md"));
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in files)
        {
            var lines = (await FileSystem.Files.ReadTextAsync(file, Token)).Split('\n').Where(line => !line.StartsWith("*REMOVED*", StringComparison.Ordinal));
            names.UnionWith(lines.SelectMany(line => Word().Matches(line)).Select(match => match.Value));
        }

        return names;
    }

    [GeneratedRegex("`([A-Za-z]+)`")]
    private static partial Regex CodeName();

    [GeneratedRegex("[A-Za-z]+")]
    private static partial Regex Word();
}
