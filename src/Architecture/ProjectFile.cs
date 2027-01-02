using System.Xml.Linq;

namespace Meadowlark.Foundation.Architecture;

/// <summary>Represents a project file read from the repository.</summary>
internal sealed record ProjectFile
{
    /// <summary>Gets the file name without <c>.csproj</c>.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the path relative to the repository root, with forward slashes.</summary>
    public required string RelativePath { get; init; }

    public required XDocument Xml { get; init; }

    /// <summary>Gets the names of the projects this project references.</summary>
    public IReadOnlyList<string> ProjectReferences =>
    [
        .. Xml.Descendants("ProjectReference")
            .Select(reference => (string?)reference.Attribute("Include"))
            .OfType<string>()
            .Select(include => Path.GetFileNameWithoutExtension(include.Replace('\\', '/'))),
    ];

    /// <summary>Gets the packages and frameworks this project's own file references, such as <c>the package Npgsql</c>.</summary>
    public IReadOnlyList<string> PackageReferences =>
    [
        .. Xml.Descendants("PackageReference").Select(reference => (Kind: "package", reference))
            .Concat(Xml.Descendants("FrameworkReference").Select(reference => (Kind: "framework", reference)))
            .Select(found => (found.Kind, Name: (string?)found.reference.Attribute("Include")))
            .Where(found => found.Name is not null)
            .Select(found => $"the {found.Kind} {found.Name}"),
    ];
}
