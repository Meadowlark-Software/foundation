using System.Text.RegularExpressions;

namespace Meadowlark.Foundation.Architecture;

/// <summary>Reads the dependency table out of a Markdown document.</summary>
internal sealed partial class DependencyTableParser
{
    private readonly IReadOnlySet<string> _projectNames;

    /// <summary>Creates a parser that counts only these names as projects in the allowed-references cells.</summary>
    public DependencyTableParser(IReadOnlySet<string> projectNames)
    {
        _projectNames = projectNames;
    }

    /// <summary>The allowed references of each project row, or null when the document has no table under a Dependencies heading.</summary>
    public IReadOnlyDictionary<string, IReadOnlySet<string>>? Parse(string markdown)
    {
        var lines = markdown.Split('\n').Select(line => line.TrimEnd('\r')).ToList();
        var heading = lines.FindIndex(line => HeadingPattern().IsMatch(line));
        if (heading < 0)
        {
            return null;
        }

        var rows = lines.Skip(heading + 1)
            .SkipWhile(line => !line.TrimStart().StartsWith('|', StringComparison.Ordinal))
            .TakeWhile(line => line.TrimStart().StartsWith('|', StringComparison.Ordinal))
            .Skip(2)
            .ToList();
        if (rows.Count == 0)
        {
            return null;
        }

        var table = new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal);
        foreach (var cells in rows.Select(row => row.Trim().Trim('|').Split('|')))
        {
            var project = Code(cells[0]).FirstOrDefault();
            if (project is null)
            {
                continue;
            }

            table[project] = cells.Length > 1
                ? Code(cells[1]).Where(_projectNames.Contains).ToHashSet(StringComparer.Ordinal)
                : new HashSet<string>(StringComparer.Ordinal);
        }

        return table;
    }

    private static IEnumerable<string> Code(string cell) => CodePattern().Matches(cell).Select(match => match.Groups[1].Value);

    [GeneratedRegex(@"^#+\s+Dependencies\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex HeadingPattern();

    [GeneratedRegex("`([^`]+)`", RegexOptions.CultureInvariant)]
    private static partial Regex CodePattern();
}
