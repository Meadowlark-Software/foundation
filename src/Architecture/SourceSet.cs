using Meadowlark.Foundation.Platform;

namespace Meadowlark.Foundation.Architecture;

/// <summary>The C# source files a source check reads.</summary>
public sealed record SourceSet
{
    /// <summary>The file system to read through.</summary>
    public required IFileSystem FileSystem { get; init; }

    /// <summary>The repository root; files are reported relative to it, with forward slashes.</summary>
    public required string RepositoryRoot { get; init; }

    /// <summary>Directories, relative to the root, searched recursively for <c>*.cs</c> files outside <c>bin</c> and <c>obj</c>.</summary>
    public required IReadOnlyList<string> Directories { get; init; }
}
