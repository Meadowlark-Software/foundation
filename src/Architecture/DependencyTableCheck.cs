using Meadowlark.Foundation.Platform;

namespace Meadowlark.Foundation.Architecture;

/// <summary>Checks project references against the dependency table in a repository's agent instructions.</summary>
/// <remarks>
/// The table sits under a heading named <c>Dependencies</c>. Each row names a project in backticks in its first cell, and
/// the projects it may reference in backticks in its second; other backticked words, such as package names, are ignored.
/// A project is a <c>*.csproj</c> file outside <c>bin</c> and <c>obj</c>, named by its file name.
/// A name may hold <c>*</c>, any run of characters, and the part <c>X</c>, a slice: one part that a row such as
/// <c>X.Services</c> matches. In a row's second cell, <c>X</c> is any slice until the words "its own", and the row's
/// own slice after them. A project takes the row naming it exactly, or else the first row whose pattern matches it.
/// </remarks>
public sealed class DependencyTableCheck : IArchitectureCheck
{
    private readonly IFileSystem _fileSystem;
    private readonly string _repositoryRoot;
    private readonly string _instructionsFile;
    private readonly IReadOnlyCollection<string> _exceptions;

    /// <summary>Creates the check.</summary>
    /// <param name="fileSystem">The file system to read through.</param>
    /// <param name="repositoryRoot">The repository root.</param>
    /// <param name="instructionsFile">The file holding the table, relative to the root, usually <c>AGENTS.md</c>.</param>
    /// <param name="exceptions">Projects allowed to break the table; each must still break it.</param>
    public DependencyTableCheck(
        IFileSystem fileSystem, string repositoryRoot, string instructionsFile, IReadOnlyCollection<string> exceptions)
    {
        _fileSystem = fileSystem;
        _repositoryRoot = repositoryRoot;
        _instructionsFile = instructionsFile;
        _exceptions = exceptions;
    }

    /// <inheritdoc/>
    public string Name => "Project references follow the dependency table";

    /// <inheritdoc/>
    public async Task<CheckResult> RunAsync(CancellationToken cancellationToken)
    {
        var instructions = await _fileSystem
            .ReadAllTextAsync(Path.Combine(_repositoryRoot, _instructionsFile), cancellationToken)
            .ConfigureAwait(false);
        var projects = await ReadProjectsAsync(cancellationToken).ConfigureAwait(false);
        var table = new DependencyTableParser(projects.Keys.ToHashSet(StringComparer.Ordinal)).Parse(instructions);

        var violations = new List<Violation>();
        if (table is null)
        {
            violations.Add(Breach(_instructionsFile, $"has no table under a 'Dependencies' heading; expected a row for each project ({projects.Count} found)"));
        }
        else
        {
            violations.AddRange(Compare(table, projects));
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
                yield return Breach(project, $"is not in the dependency table in {_instructionsFile}");
                continue;
            }

            matched.Add(row);
            foreach (var reference in references.Where(reference => !row.Allowed.Any(allowed => Allows(allowed, slice, slices, reference))))
            {
                var expected = row.Allowed.Count == 0
                    ? "no project"
                    : string.Join(", ", row.Allowed.Select(allowed => allowed.OwnSlice ? allowed.Name.Bind(slice) : allowed.Name.Text));
                yield return Breach(project, $"references {reference}, but the table allows {expected}");
            }
        }

        foreach (var row in table.Where(row => !matched.Contains(row) && !projects.Keys.Any(project => RowMatches(row, slices, project))))
        {
            yield return row.Project.IsExact
                ? Breach(row.Project.Text, $"is in the dependency table in {_instructionsFile} but no such project exists")
                : Breach(row.Project.Text, $"is a pattern in the dependency table in {_instructionsFile} that matches no project");
        }
    }

    // A slice is a name that a pattern such as X.Services binds; X alone matches only those, not every one-part name.
    private static HashSet<string> Slices(IReadOnlyList<DependencyRow> table, IEnumerable<string> projects) =>
        table.Where(row => row.Project.HasSlice && !row.Project.IsSliceAlone)
            .SelectMany(row => projects.Select(row.Project.Match))
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);

    // A row naming the project exactly wins; otherwise the first pattern that matches it, in the table's order.
    private static (DependencyRow Row, string Slice)? FindRow(IReadOnlyList<DependencyRow> table, HashSet<string> slices, string project)
    {
        var exact = table.FirstOrDefault(row => row.Project.IsExact && row.Project.Text == project);
        if (exact is not null)
        {
            return (exact, string.Empty);
        }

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

    private static Violation Breach(string subject, string message) =>
        new() { Subject = subject, Location = subject, Message = message };
}
