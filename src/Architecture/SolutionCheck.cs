using System.Xml.Linq;
using Meadowlark.Foundation.Platform;

namespace Meadowlark.Foundation.Architecture;

/// <summary>Represents a check that every project is in the solution, and that every project the solution lists exists.</summary>
/// <remarks>
/// A project missing from the solution is not built or tested by <c>dotnet build</c> and <c>dotnet test</c> at the root.
/// The solution is an <c>.slnx</c> file, and a project is a <c>*.csproj</c> file. Files in <c>bin</c>, <c>obj</c>, a
/// folder whose name starts with a dot, or <c>dotnet new</c> template content are ignored.
/// </remarks>
public sealed class SolutionCheck : IArchitectureCheck
{
    private readonly IFileSystem _fileSystem;
    private readonly string _repositoryRoot;
    private readonly string _solutionFile;
    private readonly IReadOnlyCollection<string> _exceptions;

    /// <summary>Initializes a new instance of the <see cref="SolutionCheck"/> class.</summary>
    /// <param name="repositoryRoot">The path of the repository root.</param>
    /// <param name="solutionFile">The path of the <c>.slnx</c> file, relative to the root.</param>
    /// <param name="exceptions">
    /// The paths, relative to the root, of projects allowed outside the solution, or <see langword="null"/> for none. An
    /// exception that no longer applies is reported.
    /// </param>
    /// <param name="fileSystem">The file system to read from, or <see langword="null"/> to read the disk.</param>
    public SolutionCheck(
        string repositoryRoot, string solutionFile, IReadOnlyCollection<string>? exceptions = null, IFileSystem? fileSystem = null)
    {
        _fileSystem = fileSystem ?? new PhysicalFileSystem();
        _repositoryRoot = repositoryRoot;
        _solutionFile = solutionFile;
        _exceptions = exceptions ?? [];
    }

    /// <inheritdoc/>
    public string Name => "Every project is in the solution";

    /// <inheritdoc/>
    public async Task<CheckResult> RunAsync(CancellationToken cancellationToken)
    {
        var projects = await new ProjectReader(_fileSystem, _repositoryRoot).ReadAsync(cancellationToken).ConfigureAwait(false);
        var listed = await ReadSolutionAsync(cancellationToken).ConfigureAwait(false);
        var found = projects.Select(project => project.RelativePath).ToHashSet(StringComparer.Ordinal);

        var missing = found.Where(path => !listed.Contains(path))
            .Select(path => Violation.Of(path, $"is not in {_solutionFile}; add it to the solution"));
        var stale = listed.Where(path => !found.Contains(path))
            .Select(path => Violation.Of(path, $"is in {_solutionFile}, but no such project exists"));

        return new CheckResult
        {
            Check = Name,
            Inspected = [.. found.Order(StringComparer.Ordinal)],
            Violations = KnownExceptions.Apply([.. missing.Concat(stale).OrderBy(violation => violation.Subject, StringComparer.Ordinal)], _exceptions),
        };
    }

    /// <summary>Reads the paths of the solution's projects, relative to the repository root.</summary>
    private async Task<HashSet<string>> ReadSolutionAsync(CancellationToken cancellationToken)
    {
        var solution = Path.Combine(_repositoryRoot, _solutionFile);
        var directory = Path.GetDirectoryName(solution) ?? _repositoryRoot;
        var xml = XDocument.Parse(await _fileSystem.Files.ReadTextAsync(solution, cancellationToken).ConfigureAwait(false));
        return xml.Descendants("Project")
            .Select(project => (string?)project.Attribute("Path"))
            .OfType<string>()
            .Select(path => Path.GetRelativePath(_repositoryRoot, Path.Combine(directory, path.Replace('\\', '/'))).Replace('\\', '/'))
            .ToHashSet(StringComparer.Ordinal);
    }
}
