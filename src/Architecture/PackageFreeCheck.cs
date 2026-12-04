using Meadowlark.Foundation.Platform;

namespace Meadowlark.Foundation.Architecture;

/// <summary>Checks that the given projects reference no package and no framework beyond .NET itself.</summary>
/// <remarks>
/// For a project every other may depend on, such as one of constants and value types, so that depending on it brings
/// nothing else. Only the project file is read: packages a repository adds to every project, such as analyzers, are not
/// the project's own.
/// </remarks>
public sealed class PackageFreeCheck : IArchitectureCheck
{
    private readonly IFileSystem _fileSystem;
    private readonly string _repositoryRoot;
    private readonly IReadOnlyCollection<string> _projects;

    /// <summary>Creates the check.</summary>
    /// <param name="fileSystem">The file system to read through.</param>
    /// <param name="repositoryRoot">The repository root.</param>
    /// <param name="projects">The projects held to it, by name, such as <c>Shared</c>.</param>
    public PackageFreeCheck(IFileSystem fileSystem, string repositoryRoot, IReadOnlyCollection<string> projects)
    {
        _fileSystem = fileSystem;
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
            .Select(name => new Violation { Subject = name, Location = name, Message = $"{name} is to be checked, but no such project exists" });
        var references = projects.SelectMany(project => project.Xml.Descendants()
            .Where(element => element.Name.LocalName is "PackageReference" or "FrameworkReference")
            .Select(element => new Violation
            {
                Subject = project.Name,
                Location = project.RelativePath,
                Message = $"{project.Name} references the {element.Name.LocalName.Replace("Reference", "", StringComparison.Ordinal).ToLowerInvariant()} {(string?)element.Attribute("Include")}, but must stand alone",
            }));

        return new CheckResult
        {
            Check = Name,
            Inspected = [.. projects.Select(project => project.Name).Order(StringComparer.Ordinal)],
            Violations = [.. missing, .. references],
        };
    }
}
