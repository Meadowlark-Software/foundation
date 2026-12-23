using Meadowlark.Foundation.Platform;

namespace Meadowlark.Foundation.Architecture;

/// <summary>Represents a check of project references against the dependency table in a repository's agent instructions.</summary>
/// <remarks>
/// <para>
/// The table is under a heading named <c>Dependencies</c>. Each row names one or more projects in backticks in its first
/// cell, and the projects they may reference in backticks in its second. Other backticked words, such as package names,
/// are ignored; a second cell that names no project must say "none" or "no project". A project is a <c>*.csproj</c>
/// file, named by its file name. Files in <c>bin</c>, <c>obj</c>, a folder whose name starts with a dot, or
/// <c>dotnet new</c> template content are ignored.
/// </para>
/// <para>
/// In a name, <c>*</c> matches any characters, dots included, and a part that is exactly <c>X</c> is a slice: the one
/// part that a row such as <c>X.Services</c> matches. <c>X</c> alone matches only a name that such a row makes a slice.
/// In a second cell, <c>X</c> is any slice until the words "its own", and the row's own slice after them. A project uses
/// the row that names it exactly, or else the first row, in table order, whose pattern matches it. An exact row whose
/// second cell starts with "also" adds to the references of the first pattern row that matches it.
/// </para>
/// <para>
/// Every project must match a row, test projects and tools included. The check also reports a pattern that matches no
/// project, an exact row for a project that does not exist, and a slice row, such as <c>X.Services</c>, that allows a
/// project it covers, because every slice could then reference it. Give such an exception its own row. A wildcard row,
/// such as <c>*</c>, can allow a project it covers.
/// </para>
/// </remarks>
public sealed class DependencyTableCheck : IArchitectureCheck
{
    private readonly IFileSystem _fileSystem;
    private readonly string _repositoryRoot;
    private readonly string _instructionsFile;
    private readonly IReadOnlyCollection<string> _exceptions;

    /// <summary>Initializes a new instance of the <see cref="DependencyTableCheck"/> class.</summary>
    /// <param name="repositoryRoot">The path of the repository root.</param>
    /// <param name="instructionsFile">The path of the file that contains the table, relative to the root, usually <c>AGENTS.md</c>.</param>
    /// <param name="exceptions">
    /// The projects allowed to break the table, or <see langword="null"/> for none. An exception that no longer applies is
    /// reported.
    /// </param>
    /// <param name="fileSystem">The file system to read from, or <see langword="null"/> to read the disk.</param>
    public DependencyTableCheck(
        string repositoryRoot, string instructionsFile, IReadOnlyCollection<string>? exceptions = null, IFileSystem? fileSystem = null)
    {
        _fileSystem = fileSystem ?? new PhysicalFileSystem();
        _repositoryRoot = repositoryRoot;
        _instructionsFile = instructionsFile;
        _exceptions = exceptions ?? [];
    }

    /// <inheritdoc/>
    public string Name => "Project references follow the dependency table";

    /// <inheritdoc/>
    public async Task<CheckResult> RunAsync(CancellationToken cancellationToken)
    {
        var instructions = await _fileSystem
            .Files.ReadTextAsync(Path.Combine(_repositoryRoot, _instructionsFile), cancellationToken)
            .ConfigureAwait(false);
        var projects = await ReadProjectsAsync(cancellationToken).ConfigureAwait(false);
        var table = new DependencyTableParser(projects.Keys.ToHashSet(StringComparer.Ordinal), _instructionsFile).Parse(instructions);

        var violations = new List<Violation>();
        if (table is null)
        {
            violations.Add(Violation.Of(_instructionsFile, $"has no table under a 'Dependencies' heading; expected a row for each project ({projects.Count} found)"));
        }
        else
        {
            violations.AddRange(table.Problems);
            violations.AddRange(Compare(table.Rows, projects));
        }

        return new CheckResult
        {
            Check = Name,
            Inspected = [.. projects.Keys.Order(StringComparer.Ordinal)],
            Violations = KnownExceptions.Apply(violations, _exceptions),
        };
    }

    private IEnumerable<Violation> Compare(IReadOnlyList<DependencyRow> table, Dictionary<string, IReadOnlyList<string>> projects)
    {
        var slices = Slices(table, projects.Keys);
        var matched = new HashSet<DependencyRow>();
        foreach (var (project, references) in projects.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            if (FindRow(table, slices, project) is not var (row, slice))
            {
                yield return Violation.Of(project, $"is not in the dependency table in {_instructionsFile}");
                continue;
            }

            matched.Add(row);
            var allowedReferences = row.Allowed;
            if (row.Adds)
            {
                if (FindPatternRow(table, slices, project) is not var (patternRow, patternSlice))
                {
                    yield return Violation.Of(project, $"adds to a pattern row with \"also\" in {_instructionsFile}, but no pattern row matches it");
                    continue;
                }

                matched.Add(patternRow);
                slice = patternSlice;
                allowedReferences = [.. patternRow.Allowed, .. row.Allowed];
            }

            foreach (var reference in references.Where(reference => !allowedReferences.Any(allowed => Allows(allowed, slice, slices, reference))))
            {
                var expected = allowedReferences.Count == 0
                    ? "no project"
                    : string.Join(", ", allowedReferences.Select(allowed => allowed.OwnSlice ? allowed.Name.Bind(slice) : allowed.Name.Text));
                yield return Violation.Of(project, $"references {reference}, but the table allows {expected}");
            }
        }

        // A slice row that allows a project it covers lets every slice's project reference that one. A wildcard row,
        // such as "*", can allow a project it covers, such as Shared.
        foreach (var row in table.Where(row => row.Project.HasSlice))
        {
            foreach (var covered in row.Allowed.Where(allowed => allowed.Name.IsExact && RowMatches(row, slices, allowed.Name.Text)))
            {
                yield return Violation.Of(row.Project.Text, $"allows {covered.Name.Text} in {_instructionsFile}, but the row also covers it; give the exception its own row");
            }
        }

        foreach (var row in table.Where(row => !matched.Contains(row) && !projects.Keys.Any(project => RowMatches(row, slices, project))))
        {
            yield return row.Project.IsExact
                ? Violation.Of(row.Project.Text, $"is in the dependency table in {_instructionsFile}, but no such project exists")
                : Violation.Of(row.Project.Text, $"is a pattern in the dependency table in {_instructionsFile} that matches no project");
        }
    }

    // A slice is a name that a pattern such as X.Services binds. X alone matches only slices, not every one-part name.
    private static HashSet<string> Slices(IReadOnlyList<DependencyRow> table, IEnumerable<string> projects) =>
        table.Where(row => row.Project.HasSlice && !row.Project.IsSliceAlone)
            .SelectMany(row => projects.Select(row.Project.Match))
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);

    // A row naming the project exactly wins; otherwise the first pattern that matches it, in the table's order.
    private static (DependencyRow Row, string Slice)? FindRow(IReadOnlyList<DependencyRow> table, HashSet<string> slices, string project)
    {
        var exact = table.FirstOrDefault(row => row.Project.IsExact && row.Project.Text == project);
        return exact is not null ? (exact, string.Empty) : FindPatternRow(table, slices, project);
    }

    private static (DependencyRow Row, string Slice)? FindPatternRow(IReadOnlyList<DependencyRow> table, HashSet<string> slices, string project)
    {
        foreach (var row in table.Where(row => !row.Project.IsExact && RowMatches(row, slices, project)))
        {
            return (row, row.Project.Match(project) ?? string.Empty);
        }

        return null;
    }

    private static bool RowMatches(DependencyRow row, HashSet<string> slices, string project) =>
        row.Project.Match(project) is { } slice && (!row.Project.HasSlice || slices.Contains(slice));

    private static bool Allows(AllowedReference allowed, string slice, HashSet<string> slices, string reference) =>
        allowed.Name.Match(reference) switch
        {
            null => false,
            { } when !allowed.Name.HasSlice => true,
            { } bound when allowed.OwnSlice => bound == slice,
            { } bound => slices.Contains(bound),
        };

    private async Task<Dictionary<string, IReadOnlyList<string>>> ReadProjectsAsync(CancellationToken cancellationToken)
    {
        var projects = await new ProjectReader(_fileSystem, _repositoryRoot).ReadAsync(cancellationToken).ConfigureAwait(false);
        return projects.ToDictionary(project => project.Name, project => project.ProjectReferences, StringComparer.Ordinal);
    }
}
