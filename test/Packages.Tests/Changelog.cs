using System.Text.RegularExpressions;

namespace Meadowlark.Foundation.Packages.Tests;

/// <summary>A package's CHANGELOG.md: its Unreleased entries and the versions released under their own headings.</summary>
internal sealed partial class Changelog
{
    public const string FileName = "CHANGELOG.md";

    private const string UnreleasedHeading = "## Unreleased";

    private Changelog(IReadOnlyList<string> headings, IReadOnlyList<string> unreleased)
    {
        Headings = headings;
        Unreleased = unreleased;
    }

    /// <summary>Every second-level heading, in order.</summary>
    public IReadOnlyList<string> Headings { get; }

    /// <summary>The non-blank lines under Unreleased, an entry's continuation lines included.</summary>
    public IReadOnlyList<string> Unreleased { get; }

    /// <summary>The version of the first heading after Unreleased that names one, or null when none does.</summary>
    public string? LastReleased => Headings.Skip(1).Select(heading => ReleasedHeading().Match(heading))
        .Where(match => match.Success).Select(match => match.Groups["version"].Value).FirstOrDefault();

    /// <summary>The first line of each Unreleased entry.</summary>
    public IEnumerable<string> Entries => Unreleased.Where(line => !line.StartsWith(' ', StringComparison.Ordinal));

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
