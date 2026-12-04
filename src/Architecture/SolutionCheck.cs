using System.Xml.Linq;
using Meadowlark.Foundation.Platform;

namespace Meadowlark.Foundation.Architecture;

/// <summary>Checks that every project is in the solution, and that every project the solution lists exists.</summary>
/// <remarks>
/// A project left out of the solution is not built or tested by <c>dotnet build</c> and <c>dotnet test</c> at the root,
/// so it can break unnoticed. The solution is an <c>.slnx</c> file; a project is a <c>*.csproj</c> file outside
/// <c>bin</c> and <c>obj</c>.
/// </remarks>
public sealed class SolutionCheck : IArchitectureCheck
{
    private readonly IFileSystem _fileSystem;
    private readonly string _repositoryRoot;
    private readonly string _solutionFile;
    private readonly IReadOnlyCollection<string> _exceptions;

    /// <summary>Creates the check.</summary>
    /// <param name="fileSystem">The file system to read through.</param>
    /// <param name="repositoryRoot">The repository root.</param>
    /// <param name="solutionFile">The <c>.slnx</c> file, relative to the root.</param>
    /// <param name="exceptions">Projects, by path from the root, allowed outside the solution; each must still be outside it.</param>
    public SolutionCheck(IFileSystem fileSystem, string repositoryRoot, string solutionFile, IReadOnlyCollection<string> exceptions)
    {
        _fileSystem = fileSystem;
        _repositoryRoot = repositoryRoot;
        _solutionFile = solutionFile;
        _exceptions = exceptions;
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
            .Select(path => Breach(path, $"is not in {_solutionFile}, so building and testing the solution skips it"));
        var stale = listed.Where(path => !found.Contains(path))
            .Select(path => Breach(path, $"is in {_solutionFile} but no such project exists"));

        return new CheckResult
        {
            Check = Name,
            Inspected = [.. found.Order(StringComparer.Ordinal)],
            Violations = KnownExceptions.Apply([.. missing.Concat(stale).OrderBy(violation => violation.Subject, StringComparer.Ordinal)], _exceptions),
        };
    }

    /// <summary>The solution's projects, by path from the repository root.</summary>
    private async Task<HashSet<string>> ReadSolutionAsync(CancellationToken cancellationToken)
    {
        var solution = Path.Combine(_repositoryRoot, _solutionFile);
        var directory = Path.GetDirectoryName(solution) ?? _repositoryRoot;
        var xml = XDocument.Parse(await _fileSystem.ReadAllTextAsync(solution, cancellationToken).ConfigureAwait(false));
        return xml.Descendants("Project")
            .Select(project => (string?)project.Attribute("Path"))
            .OfType<string>()
            .Select(path => Path.GetRelativePath(_repositoryRoot, Path.Combine(directory, path.Replace('\\', '/'))).Replace('\\', '/'))
            .ToHashSet(StringComparer.Ordinal);
    }

    private static Violation Breach(string subject, string message) =>
        new() { Subject = subject, Location = subject, Message = $"{subject} {message}" };
}
