using System.IO.Enumeration;
using System.Text;

namespace Meadowlark.Foundation.Platform.Testing;

/// <summary>A file system held in memory, behaving like <see cref="PhysicalFileSystem"/>, for tests.</summary>
/// <remarks>Safe to use from several threads. Last-write times come from the injected <see cref="TimeProvider"/>.</remarks>
public sealed class InMemoryFileSystem : IFileSystem
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private readonly TimeProvider _timeProvider;
    private readonly InMemoryFileSystemOptions _options;
    private readonly Dictionary<string, Entry> _entries;
    private readonly Lock _lock = new();

    /// <summary>Creates an empty file system, holding only the root of <see cref="InMemoryFileSystemOptions.CurrentDirectory"/>.</summary>
    public InMemoryFileSystem(TimeProvider timeProvider)
        : this(timeProvider, new InMemoryFileSystemOptions())
    {
    }

    /// <summary>Creates an empty file system with the given options, holding only the current directory's root.</summary>
    public InMemoryFileSystem(TimeProvider timeProvider, InMemoryFileSystemOptions options)
    {
        _timeProvider = timeProvider;
        _options = options;
        _entries = new Dictionary<string, Entry>(Comparer);
        var root = Path.GetPathRoot(options.CurrentDirectory);
        if (string.IsNullOrEmpty(root))
        {
            throw new ArgumentException(
                $"The current directory must be a rooted path, but was '{options.CurrentDirectory}'.",
                nameof(options));
        }

        _entries[root] = Entry.Directory();
    }

    private StringComparer Comparer => _options.IgnoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    /// <inheritdoc/>
    public bool FileExists(string path)
    {
        lock (_lock)
        {
            return _entries.TryGetValue(Full(path), out var entry) && !entry.IsDirectory;
        }
    }

    /// <inheritdoc/>
    public bool DirectoryExists(string path)
    {
        lock (_lock)
        {
            return _entries.TryGetValue(Full(path), out var entry) && entry.IsDirectory;
        }
    }

    /// <inheritdoc/>
    public async Task<string> ReadAllTextAsync(string path, CancellationToken cancellationToken)
    {
        var bytes = await ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
        return new StreamReader(new MemoryStream(bytes), Encoding.UTF8, detectEncodingFromByteOrderMarks: true).ReadToEnd();
    }

    /// <inheritdoc/>
    public Task<byte[]> ReadAllBytesAsync(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_lock)
        {
            return Task.FromResult(ExistingFile(path).Content.ToArray());
        }
    }

    /// <inheritdoc/>
    public Stream OpenRead(string path)
    {
        lock (_lock)
        {
            return new MemoryStream(ExistingFile(path).Content, writable: false);
        }
    }

    /// <inheritdoc/>
    public Stream Create(string path)
    {
        var full = Full(path);
        lock (_lock)
        {
            Store(full, []);
        }

        return new CommitOnDisposeStream(bytes =>
        {
            lock (_lock)
            {
                Store(full, bytes);
            }
        });
    }

    /// <inheritdoc/>
    public Task WriteAllTextAsync(string path, string text, CancellationToken cancellationToken) =>
        WriteAllBytesAsync(path, Utf8NoBom.GetBytes(text), cancellationToken);

    /// <inheritdoc/>
    public Task WriteAllBytesAsync(string path, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_lock)
        {
            Store(Full(path), bytes.ToArray());
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public void CreateDirectory(string path)
    {
        lock (_lock)
        {
            var missing = new Stack<string>();
            for (var current = Full(path); current is not null; current = Path.GetDirectoryName(current))
            {
                if (_entries.TryGetValue(current, out var entry))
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
                _entries[directory] = Entry.Directory();
            }
        }
    }

    /// <inheritdoc/>
    public void DeleteFile(string path)
    {
        var full = Full(path);
        lock (_lock)
        {
            RequireParentDirectory(full, path);
            if (_entries.TryGetValue(full, out var entry) && entry.IsDirectory)
            {
                throw new UnauthorizedAccessException($"Access to the path '{path}' is denied.");
            }

            _entries.Remove(full);
        }
    }

    /// <inheritdoc/>
    public void DeleteDirectory(string path, bool recursive)
    {
        var full = Full(path);
        lock (_lock)
        {
            if (!_entries.TryGetValue(full, out var entry) || !entry.IsDirectory)
            {
                throw new DirectoryNotFoundException($"Could not find a part of the path '{path}'.");
            }

            var descendants = _entries.Keys.Where(key => IsDescendant(key, full)).ToList();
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

    /// <inheritdoc/>
    public void MoveFile(string source, string destination, bool overwrite)
    {
        lock (_lock)
        {
            var (from, entry) = Transfer(source, destination, overwrite, out var to);
            _entries.Remove(from);
            _entries[to] = entry;
        }
    }

    /// <inheritdoc/>
    public void CopyFile(string source, string destination, bool overwrite)
    {
        lock (_lock)
        {
            var (_, entry) = Transfer(source, destination, overwrite, out var to);
            _entries[to] = entry with { Content = entry.Content.ToArray() };
        }
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> GetFiles(string directory, string pattern, bool recursive) =>
        List(directory, pattern, recursive, directories: false);

    /// <inheritdoc/>
    public IReadOnlyList<string> GetDirectories(string directory, string pattern, bool recursive) =>
        List(directory, pattern, recursive, directories: true);

    /// <inheritdoc/>
    public DateTimeOffset GetLastWriteTime(string path)
    {
        lock (_lock)
        {
            return ExistingFile(path).LastWrite;
        }
    }

    /// <inheritdoc/>
    public long GetLength(string path)
    {
        lock (_lock)
        {
            return ExistingFile(path).Content.Length;
        }
    }

    private string Full(string path)
    {
        var full = Path.GetFullPath(path, _options.CurrentDirectory);
        var root = Path.GetPathRoot(full) ?? string.Empty;
        return full.Length > root.Length ? Path.TrimEndingDirectorySeparator(full) : full;
    }

    private bool IsDescendant(string candidate, string directory)
    {
        var prefix = Path.EndsInDirectorySeparator(directory) ? directory : directory + Path.DirectorySeparatorChar;
        return candidate.Length > prefix.Length
            && candidate.StartsWith(prefix, _options.IgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }

    private Entry ExistingFile(string path)
    {
        var full = Full(path);
        if (_entries.TryGetValue(full, out var entry))
        {
            return entry.IsDirectory
                ? throw new UnauthorizedAccessException($"Access to the path '{path}' is denied.")
                : entry;
        }

        RequireParentDirectory(full, path);
        throw new FileNotFoundException($"Could not find file '{path}'.", path);
    }

    private void RequireParentDirectory(string full, string path)
    {
        var parent = Path.GetDirectoryName(full);
        if (parent is not null && !(_entries.TryGetValue(parent, out var entry) && entry.IsDirectory))
        {
            throw new DirectoryNotFoundException($"Could not find a part of the path '{path}'.");
        }
    }

    private void Store(string full, byte[] content)
    {
        RequireParentDirectory(full, full);
        if (_entries.TryGetValue(full, out var existing) && existing.IsDirectory)
        {
            throw new UnauthorizedAccessException($"Access to the path '{full}' is denied.");
        }

        _entries[full] = Entry.File(content, _timeProvider.GetUtcNow());
    }

    private (string From, Entry Entry) Transfer(string source, string destination, bool overwrite, out string to)
    {
        var from = Full(source);
        to = Full(destination);
        var entry = ExistingFile(source);
        RequireParentDirectory(to, destination);
        if (_entries.TryGetValue(to, out var existing))
        {
            if (existing.IsDirectory || !overwrite)
            {
                throw new IOException($"The file '{destination}' already exists.");
            }
        }

        return (from, entry);
    }

    private List<string> List(string directory, string pattern, bool recursive, bool directories)
    {
        var full = Full(directory);
        lock (_lock)
        {
            if (!(_entries.TryGetValue(full, out var entry) && entry.IsDirectory))
            {
                throw new DirectoryNotFoundException($"Could not find a part of the path '{directory}'.");
            }

            var matches = _entries
                .Where(pair => pair.Value.IsDirectory == directories && IsDescendant(pair.Key, full))
                .Where(pair => recursive || Comparer.Equals(Path.GetDirectoryName(pair.Key), full))
                .Where(pair => FileSystemName.MatchesSimpleExpression(pattern, Path.GetFileName(pair.Key), _options.IgnoreCase))
                .Select(pair => pair.Key)
                .ToList();
            matches.Sort(StringComparer.Ordinal);
            return matches;
        }
    }

    private sealed record Entry(bool IsDirectory, byte[] Content, DateTimeOffset LastWrite)
    {
        public static Entry Directory() => new(true, [], DateTimeOffset.MinValue);

        public static Entry File(byte[] content, DateTimeOffset lastWrite) => new(false, content, lastWrite);
    }
}
