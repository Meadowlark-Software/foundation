using System.Xml.Linq;

namespace Meadowlark.Foundation.Architecture;

/// <summary>A project file of the repository, read.</summary>
internal sealed record ProjectFile
{
    /// <summary>The file's name without <c>.csproj</c>, which the shared rules use to name a project.</summary>
    public required string Name { get; init; }

    /// <summary>The path from the repository root, with forward slashes.</summary>
    public required string RelativePath { get; init; }

    public required XDocument Xml { get; init; }

    /// <summary>The names of the projects it references.</summary>
    public IReadOnlyList<string> ProjectReferences =>
    [
        .. Xml.Descendants("ProjectReference")
            .Select(reference => (string?)reference.Attribute("Include"))
            .OfType<string>()
            .Select(include => Path.GetFileNameWithoutExtension(include.Replace('\\', '/'))),
    ];
}
