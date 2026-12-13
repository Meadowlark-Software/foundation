using System.IO.Enumeration;

namespace Meadowlark.Foundation.Platform.Testing;

/// <summary>The entries of an <see cref="InMemoryFileSystem"/>, keyed by full path, with System.IO's failures.</summary>
/// <remarks>Not thread-safe by itself: the two halves of the file system share it, and hold <see cref="Lock"/> around every call.</remarks>
internal sealed class EntryTable
{
    private readonly InMemoryPaths _paths;
    private readonly Dictionary<string, InMemoryEntry> _entries;

    public EntryTable(InMemoryPaths paths, string root)
    {
        _paths = paths;
        _entries = new Dictionary<string, InMemoryEntry>(paths.Comparer) { [root] = InMemoryEntry.Directory() };
    }

    public Lock Lock { get; } = new();

    public InMemoryEntry? Find(string full) => _entries.GetValueOrDefault(full);

    public void Set(string full, InMemoryEntry entry) => _entries[full] = entry;

    public void Remove(string full) => _entries.Remove(full);

    public InMemoryEntry ExistingFile(string full, string path)
    {
        if (_entries.TryGetValue(full, out var entry))
        {
            return entry.IsDirectory ? throw new UnauthorizedAccessException($"Access to the path '{path}' is denied.") : entry;
        }

        RequireParentDirectory(full, path);
        throw new FileNotFoundException($"Could not find file '{path}'.", path);
    }

    public void RequireParentDirectory(string full, string path)
    {
        var parent = Path.GetDirectoryName(full);
        if (parent is not null && Find(parent) is not { IsDirectory: true })
        {
            throw new DirectoryNotFoundException($"Could not find a part of the path '{path}'.");
        }
    }

    public void RequireDirectory(string full, string path)
    {
        if (Find(full) is not { IsDirectory: true })
        {
            throw new DirectoryNotFoundException($"Could not find a part of the path '{path}'.");
        }
    }

    public List<string> Descendants(string directory) => [.. _entries.Keys.Where(key => _paths.IsDescendant(key, directory))];

    public List<string> List(string directory, string pattern, bool recursive, bool directories)
    {
        var matches = _entries
            .Where(pair => pair.Value.IsDirectory == directories && _paths.IsDescendant(pair.Key, directory))
            .Where(pair => recursive || _paths.Comparer.Equals(Path.GetDirectoryName(pair.Key), directory))
            .Where(pair => FileSystemName.MatchesSimpleExpression(pattern, Path.GetFileName(pair.Key), _paths.Comparer == StringComparer.OrdinalIgnoreCase))
            .Select(pair => pair.Key)
            .ToList();
        matches.Sort(StringComparer.Ordinal);
        return matches;
    }
}
