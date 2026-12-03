using System.Xml.Linq;
using Meadowlark.Foundation.Platform;

namespace Meadowlark.Foundation.Architecture;

/// <summary>Checks project references against the dependency table in a repository's agent instructions.</summary>
/// <remarks>
/// The table sits under a heading named <c>Dependencies</c>. Each row names a project in backticks in its first cell, and
/// the projects it may reference in backticks in its second; other backticked words, such as package names, are ignored.
/// A project is a <c>*.csproj</c> file outside <c>bin</c> and <c>obj</c>, named by its file name.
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
            violations.Add(Breach(_instructionsFile, $"has no table under a 'Dependencies' heading; expected one row per project ({projects.Count} found)"));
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

    private IEnumerable<Violation> Compare(IReadOnlyDictionary<string, IReadOnlySet<string>> table, Dictionary<string, IReadOnlyList<string>> projects)
    {
        foreach (var (project, references) in projects.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            if (!table.TryGetValue(project, out var allowed))
            {
                yield return Breach(project, $"is not in the dependency table in {_instructionsFile}");
                continue;
            }

            foreach (var reference in references.Where(reference => !allowed.Contains(reference)))
            {
                var expected = allowed.Count == 0 ? "no project" : string.Join(", ", allowed.Order(StringComparer.Ordinal));
                yield return Breach(project, $"references {reference}, but the table allows {expected}");
            }
        }

        foreach (var row in table.Keys.Where(row => !projects.ContainsKey(row)))
        {
            yield return Breach(row, $"is in the dependency table in {_instructionsFile} but no such project exists");
        }
    }

    private async Task<Dictionary<string, IReadOnlyList<string>>> ReadProjectsAsync(CancellationToken cancellationToken)
    {
        var projects = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (var path in _fileSystem.GetFiles(_repositoryRoot, "*.csproj", recursive: true))
        {
            var relative = Path.GetRelativePath(_repositoryRoot, path).Replace('\\', '/');
            if (relative.Split('/').Any(part => part is "bin" or "obj"))
            {
                continue;
            }

            var xml = XDocument.Parse(await _fileSystem.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false));
            projects[Path.GetFileNameWithoutExtension(path)] = [.. xml.Descendants("ProjectReference")
                .Select(reference => (string?)reference.Attribute("Include"))
                .OfType<string>()
                .Select(include => Path.GetFileNameWithoutExtension(include.Replace('\\', '/')))];
        }

        return projects;
    }

    private static Violation Breach(string subject, string message) =>
        new() { Subject = subject, Location = subject, Message = message };
}
