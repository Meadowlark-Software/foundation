namespace Meadowlark.Foundation.Platform.Testing;

/// <summary>Resolves and compares paths the way an <see cref="InMemoryFileSystem"/>'s options say.</summary>
internal sealed class InMemoryPaths
{
    private readonly InMemoryFileSystemOptions _options;

    public InMemoryPaths(InMemoryFileSystemOptions options)
    {
        _options = options;
    }

    public StringComparer Comparer => _options.IgnoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    /// <summary>The full path, resolved against the current directory, with no trailing separator except at a root.</summary>
    public string Full(string path)
    {
        var full = Path.GetFullPath(path, _options.CurrentDirectory);
        var root = Path.GetPathRoot(full) ?? string.Empty;
        return full.Length > root.Length ? Path.TrimEndingDirectorySeparator(full) : full;
    }

    /// <summary>The directory holding a path, or null for a root; a trailing separator counts, as in <c>Directory.GetParent</c>.</summary>
    public string? Parent(string path) => Path.GetDirectoryName(Path.GetFullPath(path, _options.CurrentDirectory));

    /// <summary>Whether a full path lies anywhere under a full directory path.</summary>
    public bool IsDescendant(string candidate, string directory)
    {
        var prefix = Path.EndsInDirectorySeparator(directory) ? directory : directory + Path.DirectorySeparatorChar;
        return candidate.Length > prefix.Length
            && candidate.StartsWith(prefix, _options.IgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }
}
