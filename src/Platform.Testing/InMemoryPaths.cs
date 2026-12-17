namespace Meadowlark.Foundation.Platform.Testing;

/// <summary>Provides path resolution and comparison for an <see cref="InMemoryFileSystem"/>, as its options specify.</summary>
internal sealed class InMemoryPaths
{
    private readonly InMemoryFileSystemOptions _options;

    public InMemoryPaths(InMemoryFileSystemOptions options)
    {
        _options = options;
    }

    public StringComparer Comparer => _options.IgnoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    /// <summary>Gets the full path, resolved against the current directory, with no trailing separator except at a root.</summary>
    public string Full(string path)
    {
        var full = Path.GetFullPath(path, _options.CurrentDirectory);
        var root = Path.GetPathRoot(full) ?? string.Empty;
        return full.Length > root.Length ? Path.TrimEndingDirectorySeparator(full) : full;
    }

    /// <summary>Gets the parent directory of a path, or <see langword="null"/> for a root.</summary>
    /// <remarks>As in <c>Directory.GetParent</c>, a trailing separator counts as a path segment.</remarks>
    public string? Parent(string path) => Path.GetDirectoryName(Path.GetFullPath(path, _options.CurrentDirectory));

    /// <summary>Determines whether a full path is anywhere under a full directory path.</summary>
    public bool IsDescendant(string candidate, string directory)
    {
        var prefix = Path.EndsInDirectorySeparator(directory) ? directory : directory + Path.DirectorySeparatorChar;
        return candidate.Length > prefix.Length
            && candidate.StartsWith(prefix, _options.IgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }
}
