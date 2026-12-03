using System.Text;

namespace Meadowlark.Foundation.Platform.Testing;

/// <summary>A file system held in memory, behaving like <see cref="PhysicalFileSystem"/>, for tests.</summary>
/// <remarks>Safe to use from several threads. Last-write times come from the injected <see cref="TimeProvider"/>.</remarks>
public sealed class InMemoryFileSystem : IFileSystem
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private readonly TimeProvider _timeProvider;
    private readonly InMemoryPaths _paths;
    private readonly EntryTable _entries;
    private readonly Lock _lock = new();

    /// <summary>Creates an empty file system, holding only the root of <see cref="InMemoryFileSystemOptions.CurrentDirectory"/>.</summary>
    public InMemoryFileSystem(TimeProvider timeProvider)
        : this(timeProvider, new InMemoryFileSystemOptions())
    {
    }

    /// <summary>Creates an empty file system with the given options, holding only the current directory's root.</summary>
    public InMemoryFileSystem(TimeProvider timeProvider, InMemoryFileSystemOptions options)
    {
        var root = Path.GetPathRoot(options.CurrentDirectory);
        if (string.IsNullOrEmpty(root))
        {
            throw new ArgumentException(
                $"The current directory must be a rooted path, but was '{options.CurrentDirectory}'.",
                nameof(options));
        }

        _timeProvider = timeProvider;
        _paths = new InMemoryPaths(options);
        _entries = new EntryTable(_paths, root);
    }

    /// <inheritdoc/>
    public bool FileExists(string path)
    {
        lock (_lock)
        {
            return _entries.Find(_paths.Full(path)) is { IsDirectory: false };
        }
    }

    /// <inheritdoc/>
    public bool DirectoryExists(string path)
    {
        lock (_lock)
        {
            return _entries.Find(_paths.Full(path)) is { IsDirectory: true };
        }
    }

    /// <inheritdoc/>
    public async Task<string> ReadAllTextAsync(string path, CancellationToken cancellationToken)
    {
        var bytes = await ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
        using var reader = new StreamReader(new MemoryStream(bytes), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task<byte[]> ReadAllBytesAsync(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_lock)
        {
            return Task.FromResult(_entries.ExistingFile(_paths.Full(path), path).Content.ToArray());
        }
    }

    /// <inheritdoc/>
    public Stream OpenRead(string path)
    {
        lock (_lock)
        {
            return new MemoryStream(_entries.ExistingFile(_paths.Full(path), path).Content, writable: false);
        }
    }

    /// <inheritdoc/>
    public Stream Create(string path)
    {
        var full = _paths.Full(path);
        lock (_lock)
        {
            Store(full, path, []);
        }

        return new CommitOnDisposeStream(bytes =>
        {
            lock (_lock)
            {
                Store(full, path, bytes);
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
            Store(_paths.Full(path), path, bytes.ToArray());
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public void CreateDirectory(string path)
    {
        lock (_lock)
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

    /// <inheritdoc/>
    public void DeleteFile(string path)
    {
        var full = _paths.Full(path);
        lock (_lock)
        {
            _entries.RequireParentDirectory(full, path);
            if (_entries.Find(full) is { IsDirectory: true })
            {
                throw new UnauthorizedAccessException($"Access to the path '{path}' is denied.");
            }

            _entries.Remove(full);
        }
    }

    /// <inheritdoc/>
    public void DeleteDirectory(string path, bool recursive)
    {
        var full = _paths.Full(path);
        lock (_lock)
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

    /// <inheritdoc/>
    public void MoveFile(string source, string destination, bool overwrite)
    {
        lock (_lock)
        {
            var (from, to, entry) = Transfer(source, destination, overwrite);
            _entries.Remove(from);
            _entries.Set(to, entry);
        }
    }

    /// <inheritdoc/>
    public void CopyFile(string source, string destination, bool overwrite)
    {
        lock (_lock)
        {
            var (_, to, entry) = Transfer(source, destination, overwrite);
            _entries.Set(to, entry with { Content = entry.Content.ToArray() });
        }
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> GetFiles(string directory, string pattern, bool recursive)
    {
        var full = _paths.Full(directory);
        lock (_lock)
        {
            _entries.RequireDirectory(full, directory);
            return _entries.List(full, pattern, recursive, directories: false);
        }
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> GetDirectories(string directory, string pattern, bool recursive)
    {
        var full = _paths.Full(directory);
        lock (_lock)
        {
            _entries.RequireDirectory(full, directory);
            return _entries.List(full, pattern, recursive, directories: true);
        }
    }

    /// <inheritdoc/>
    public DateTimeOffset GetLastWriteTime(string path)
    {
        lock (_lock)
        {
            return _entries.ExistingFile(_paths.Full(path), path).LastWrite;
        }
    }

    /// <inheritdoc/>
    public long GetLength(string path)
    {
        lock (_lock)
        {
            return _entries.ExistingFile(_paths.Full(path), path).Content.Length;
        }
    }

    private void Store(string full, string path, byte[] content)
    {
        _entries.RequireParentDirectory(full, path);
        if (_entries.Find(full) is { IsDirectory: true })
        {
            throw new UnauthorizedAccessException($"Access to the path '{path}' is denied.");
        }

        _entries.Set(full, InMemoryEntry.File(content, _timeProvider.GetUtcNow()));
    }

    private (string From, string To, InMemoryEntry Entry) Transfer(string source, string destination, bool overwrite)
    {
        var from = _paths.Full(source);
        var to = _paths.Full(destination);
        var entry = _entries.ExistingFile(from, source);
        _entries.RequireParentDirectory(to, destination);
        if (_entries.Find(to) is { } existing && (existing.IsDirectory || !overwrite))
        {
            throw new IOException($"The file '{destination}' already exists.");
        }

        return (from, to, entry);
    }
}
