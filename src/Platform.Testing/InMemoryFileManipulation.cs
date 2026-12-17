using System.Text;

namespace Meadowlark.Foundation.Platform.Testing;

/// <summary>Provides the file operations of an <see cref="InMemoryFileSystem"/>.</summary>
internal sealed class InMemoryFileManipulation : IFileManipulation
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private readonly TimeProvider _timeProvider;
    private readonly InMemoryPaths _paths;
    private readonly EntryTable _entries;

    public InMemoryFileManipulation(TimeProvider timeProvider, InMemoryPaths paths, EntryTable entries)
    {
        _timeProvider = timeProvider;
        _paths = paths;
        _entries = entries;
    }

    public bool Exists(string path)
    {
        lock (_entries.Lock)
        {
            return _entries.Find(_paths.Full(path)) is { IsDirectory: false };
        }
    }

    public DateTimeOffset LastWriteUtc(string path)
    {
        lock (_entries.Lock)
        {
            return _entries.ExistingFile(_paths.Full(path), path).LastWrite;
        }
    }

    public string ReadText(string path)
    {
        using var reader = new StreamReader(OpenRead(path));
        return reader.ReadToEnd();
    }

    public Task<string> ReadTextAsync(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(ReadText(path));
    }

    // Not an iterator itself, so a missing file throws here, as File.ReadLines does, and not at the first line.
    public IEnumerable<string> ReadLines(string path) => Lines(ReadBytes(path));

    public Task<IReadOnlyList<string>> ReadLinesAsync(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<string>>([.. ReadLines(path)]);
    }

    public byte[] ReadBytes(string path)
    {
        lock (_entries.Lock)
        {
            return _entries.ExistingFile(_paths.Full(path), path).Content.ToArray();
        }
    }

    public void WriteText(string path, string content) => WriteBytes(path, Utf8NoBom.GetBytes(content));

    public Task WriteTextAsync(string path, string content, CancellationToken cancellationToken) =>
        WriteBytesAsync(path, Utf8NoBom.GetBytes(content), cancellationToken);

    public void WriteBytes(string path, ReadOnlyMemory<byte> content) => Store(_paths.Full(path), path, content.ToArray());

    public Task WriteBytesAsync(string path, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        WriteBytes(path, content);
        return Task.CompletedTask;
    }

    public Stream OpenRead(string path) => new MemoryStream(ReadBytes(path), writable: false);

    public Stream OpenWrite(string path)
    {
        var full = _paths.Full(path);
        Store(full, path, []);
        return new CommittingStream(bytes => Store(full, path, bytes));
    }

    public void Move(string source, string destination, bool overwrite)
    {
        var from = _paths.Full(source);
        var to = _paths.Full(destination);
        lock (_entries.Lock)
        {
            var entry = _entries.ExistingFile(from, source);
            _entries.RequireParentDirectory(to, destination);
            if (_entries.Find(to) is { } existing && (existing.IsDirectory || !overwrite))
            {
                throw new IOException($"The file '{destination}' already exists.");
            }

            _entries.Remove(from);
            _entries.Set(to, entry);
        }
    }

    public void Delete(string path)
    {
        var full = _paths.Full(path);
        lock (_entries.Lock)
        {
            if (_entries.Find(full) is { IsDirectory: true })
            {
                throw new UnauthorizedAccessException($"Access to the path '{path}' is denied.");
            }

            _entries.Remove(full);
        }
    }

    private static IEnumerable<string> Lines(byte[] content)
    {
        using var reader = new StreamReader(new MemoryStream(content));
        while (reader.ReadLine() is { } line)
        {
            yield return line;
        }
    }

    private void Store(string full, string path, byte[] content)
    {
        lock (_entries.Lock)
        {
            _entries.RequireParentDirectory(full, path);
            if (_entries.Find(full) is { IsDirectory: true })
            {
                throw new UnauthorizedAccessException($"Access to the path '{path}' is denied.");
            }

            _entries.Set(full, InMemoryEntry.File(content, _timeProvider.GetUtcNow()));
        }
    }
}
