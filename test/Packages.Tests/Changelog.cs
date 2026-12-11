using System.Text.RegularExpressions;

namespace Meadowlark.Foundation.Packages.Tests;

internal sealed partial class Changelog
{
    public const string FileName = "CHANGELOG.md";

    public const string EveryPackage = "Every package";

    private const string UnreleasedHeading = "## Unreleased";

    private const string PackageHeading = "### ";

    private Changelog(IReadOnlyList<string> headings, IReadOnlyList<string> unreleased)
    {
        Headings = headings;
        UnreleasedLines = unreleased;
    }

    public IReadOnlyList<string> Headings { get; }

    public IReadOnlyList<string> UnreleasedLines { get; }

    public string? LastReleased => Headings.Skip(1).Select(heading => ReleasedHeading().Match(heading))
        .Where(match => match.Success).Select(match => match.Groups["version"].Value).FirstOrDefault();

    public IEnumerable<string> UnreleasedPackages => UnreleasedLines
        .Where(line => line.StartsWith(PackageHeading, StringComparison.Ordinal))
        .Select(line => line[PackageHeading.Length..].Trim());

    // The first line of each Unreleased entry.
    public IEnumerable<string> Entries => UnreleasedLines
        .Where(line => !line.StartsWith(' ', StringComparison.Ordinal) && !line.StartsWith(PackageHeading, StringComparison.Ordinal));

    // Whether an entry comes before the first package's heading, which leaves it belonging to no package.
    public bool HasEntryOutsideAPackage => UnreleasedLines
        .TakeWhile(line => !line.StartsWith(PackageHeading, StringComparison.Ordinal))
        .Any();

    public static Changelog Parse(string text)
    {
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        var headings = lines.Where(line => line.StartsWith("## ", StringComparison.Ordinal)).ToList();
        var unreleased = lines.SkipWhile(line => line != UnreleasedHeading).Skip(1)
            .TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal))
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .ToList();
        return new Changelog(headings, unreleased);
    }

    public static bool IsEntry(string line) => EntryLine().IsMatch(line);

    [GeneratedRegex(@"^## (?<version>\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?)( \(\d{4}-\d{2}-\d{2}\))?$")]
    private static partial Regex ReleasedHeading();

    [GeneratedRegex(@"^- \*\*(Added|Changed|Fixed|Removed|Upgrading)\*\* \S")]
    private static partial Regex EntryLine();
}
