using System.Text.RegularExpressions;

namespace Meadowlark.Foundation.Architecture;

/// <summary>Provides a parser for the dependency table in a Markdown document.</summary>
internal sealed partial class DependencyTableParser
{
    private const string OwnMarker = "its own";

    private readonly IReadOnlySet<string> _projectNames;
    private readonly string _instructionsFile;

    /// <summary>Initializes a new instance of the <see cref="DependencyTableParser"/> class.</summary>
    /// <remarks>In a references cell, only these names and names with a wildcard or placeholder count as projects.</remarks>
    public DependencyTableParser(IReadOnlySet<string> projectNames, string instructionsFile)
    {
        _projectNames = projectNames;
        _instructionsFile = instructionsFile;
    }

    /// <summary>Parses the table, or returns <see langword="null"/> if the document has no table under a Dependencies heading.</summary>
    public DependencyTable? Parse(string markdown)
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
        var problems = new List<Violation>();
        foreach (var cells in rows.Select(row => row.Trim().Trim('|').Split('|')))
        {
            var cell = cells.Length > 1 ? cells[1] : string.Empty;
            var allowed = Allowed(cell);
            var adds = AlsoPattern().IsMatch(cell);
            var packageFree = NoPackagePattern().IsMatch(cell);
            foreach (var project in CodePattern().Matches(cells[0]).Select(match => NamePattern.Parse(match.Groups[1].Value)))
            {
                var row = new DependencyRow { Project = project, Allowed = allowed, Adds = adds, PackageFree = packageFree };
                table.Add(row);
                problems.AddRange(Check(row, cell));
            }
        }

        return new DependencyTable { Rows = table, Problems = problems };
    }

    private IEnumerable<Violation> Check(DependencyRow row, string cell)
    {
        if (row.Allowed.Count == 0 && !NonePattern().IsMatch(cell))
        {
            yield return Violation.Of(row.Project.Text, $"has a references cell in {_instructionsFile} that names no project in backticks; write \"none\" if it may reference none");
        }

        if (row.Adds && !row.Project.IsExact)
        {
            yield return Violation.Of(row.Project.Text, $"starts its references with \"also\" in {_instructionsFile}, which only a row naming one project may do");
        }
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

    [GeneratedRegex(@"^\s*also\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex AlsoPattern();

    [GeneratedRegex(@"\bno package\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex NoPackagePattern();

    [GeneratedRegex(@"\b(none|no project)\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex NonePattern();
}
