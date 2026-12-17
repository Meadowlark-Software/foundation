namespace Meadowlark.Foundation.Platform.Testing;

/// <summary>Provides the directory operations of an <see cref="InMemoryFileSystem"/>.</summary>
internal sealed class InMemoryDirectoryManipulation : IDirectoryManipulation
{
    private const string Everything = "*";

    private readonly InMemoryPaths _paths;
    private readonly EntryTable _entries;

    public InMemoryDirectoryManipulation(InMemoryPaths paths, EntryTable entries)
    {
        _paths = paths;
        _entries = entries;
    }

    public bool Exists(string path)
    {
        lock (_entries.Lock)
        {
            return _entries.Find(_paths.Full(path)) is { IsDirectory: true };
        }
    }

    public void Create(string path)
    {
        lock (_entries.Lock)
        {
            var missing = new Stack<string>();
            for (var current = _paths.Full(path); current is not null; current = Path.GetDirectoryName(current))
            {
                var entry = _entries.Find(current);
                if (entry is not null)
                {
                    if (!entry.IsDirectory)
                    {
                        throw new IOException($"The file '{current}' already exists.");
                    }

                    break;
                }

                missing.Push(current);
            }

            foreach (var directory in missing)
            {
                _entries.Set(directory, InMemoryEntry.Directory());
            }
        }
    }

    public void Delete(string path, bool recursive)
    {
        var full = _paths.Full(path);
        lock (_entries.Lock)
        {
            _entries.RequireDirectory(full, path);
            var descendants = _entries.Descendants(full);
            if (descendants.Count > 0 && !recursive)
            {
                throw new IOException($"Directory not empty : '{path}'");
            }

            foreach (var descendant in descendants)
            {
                _entries.Remove(descendant);
            }

            _entries.Remove(full);
        }
    }

    public IReadOnlyList<string> EnumerateFiles(string path, string pattern) =>
        List(path, pattern, recursive: false, directories: false);

    public IReadOnlyList<string> EnumerateFilesRecursively(string path, string pattern) =>
        List(path, pattern, recursive: true, directories: false);

    public IReadOnlyList<string> EnumerateDirectories(string path) =>
        List(path, Everything, recursive: false, directories: true);

    public string? GetParent(string path) => _paths.Parent(path);

    private List<string> List(string path, string pattern, bool recursive, bool directories)
    {
        var full = _paths.Full(path);
        lock (_entries.Lock)
        {
            _entries.RequireDirectory(full, path);
            return _entries.List(full, pattern, recursive, directories);
        }
    }
}
