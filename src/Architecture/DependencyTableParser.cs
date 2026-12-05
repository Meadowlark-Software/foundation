using System.Text.RegularExpressions;

namespace Meadowlark.Foundation.Architecture;

/// <summary>Reads the dependency table out of a Markdown document.</summary>
internal sealed partial class DependencyTableParser
{
    private const string OwnMarker = "its own";

    private readonly IReadOnlySet<string> _projectNames;

    /// <summary>Creates a parser that counts only these names, and names with a wildcard or placeholder, as projects in the allowed-references cells.</summary>
    public DependencyTableParser(IReadOnlySet<string> projectNames)
    {
        _projectNames = projectNames;
    }

    /// <summary>The table's rows in order, or null when the document has no table under a Dependencies heading.</summary>
    public IReadOnlyList<DependencyRow>? Parse(string markdown)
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

        var table = new List<DependencyRow>();
        foreach (var cells in rows.Select(row => row.Trim().Trim('|').Split('|')))
        {
            var project = CodePattern().Match(cells[0]);
            if (!project.Success)
            {
                continue;
            }

            table.Add(new DependencyRow
            {
                Project = NamePattern.Parse(project.Groups[1].Value),
                Allowed = cells.Length > 1 ? Allowed(cells[1]) : [],
            });
        }

        return table;
    }

    private List<AllowedReference> Allowed(string cell)
    {
        // "its own `X`" binds the placeholder to the row's slice for the rest of the cell; before it, X is any slice.
        var own = cell.IndexOf(OwnMarker, StringComparison.OrdinalIgnoreCase);
        return [.. CodePattern().Matches(cell)
            .Select(match => (Name: NamePattern.Parse(match.Groups[1].Value), match.Index))
            .Where(code => !code.Name.IsExact || _projectNames.Contains(code.Name.Text))
            .Select(code => new AllowedReference { Name = code.Name, OwnSlice = code.Name.HasSlice && own >= 0 && code.Index > own })];
    }

    [GeneratedRegex(@"^#+\s+Dependencies\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex HeadingPattern();

    [GeneratedRegex("`([^`]+)`", RegexOptions.CultureInvariant)]
    private static partial Regex CodePattern();
}
