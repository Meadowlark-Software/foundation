using Meadowlark.Foundation.Platform;

namespace Meadowlark.Foundation.Architecture;

/// <summary>Represents a check that the given projects reference no package and no framework other than .NET itself.</summary>
/// <remarks>
/// Use it for a project that every other project can depend on, such as one that contains constants and value types.
/// The check reads only the project file, so it allows packages the repository adds to every project, such as
/// analyzers.
/// </remarks>
public sealed class PackageFreeCheck : IArchitectureCheck
{
    private readonly IFileSystem _fileSystem;
    private readonly string _repositoryRoot;
    private readonly IReadOnlyCollection<string> _projects;

    /// <summary>Initializes a new instance of the <see cref="PackageFreeCheck"/> class.</summary>
    /// <param name="repositoryRoot">The path of the repository root.</param>
    /// <param name="projects">The names of the projects to check, such as <c>Shared</c>.</param>
    /// <param name="fileSystem">The file system to read from, or <see langword="null"/> to read the disk.</param>
    public PackageFreeCheck(string repositoryRoot, IReadOnlyCollection<string> projects, IFileSystem? fileSystem = null)
    {
        _fileSystem = fileSystem ?? new PhysicalFileSystem();
        _repositoryRoot = repositoryRoot;
        _projects = projects;
    }

    /// <inheritdoc/>
    public string Name => "Projects that must stand alone reference no package or framework";

    /// <inheritdoc/>
    public async Task<CheckResult> RunAsync(CancellationToken cancellationToken)
    {
        var projects = (await new ProjectReader(_fileSystem, _repositoryRoot).ReadAsync(cancellationToken).ConfigureAwait(false))
            .Where(project => _projects.Contains(project.Name, StringComparer.Ordinal))
            .ToList();

        var missing = _projects.Where(name => !projects.Any(project => string.Equals(project.Name, name, StringComparison.Ordinal)))
            .Select(name => Violation.Of(name, "is listed to be checked, but no such project exists"));
        var references = projects.SelectMany(project => project.Xml.Descendants()
            .Where(element => element.Name.LocalName is "PackageReference" or "FrameworkReference")
            .Select(element => Violation.Of(
                project.Name,
                $"references the {element.Name.LocalName.Replace("Reference", "", StringComparison.Ordinal).ToLowerInvariant()} {(string?)element.Attribute("Include")}, but must stand alone",
                project.RelativePath)));

        return new CheckResult
        {
            Check = Name,
            Inspected = [.. projects.Select(project => project.Name).Order(StringComparer.Ordinal)],
            Violations = [.. missing, .. references],
        };
    }
}
