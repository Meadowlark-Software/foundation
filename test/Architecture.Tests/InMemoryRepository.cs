using Meadowlark.Foundation.Platform;
using Meadowlark.Foundation.Platform.Testing;

namespace Meadowlark.Foundation.Architecture.Tests;

/// <summary>A repository held in an in-memory file system, for feeding checks small sources.</summary>
public sealed class InMemoryRepository
{
    private readonly InMemoryFileSystem _fileSystem = new(TimeProvider.System);

    public InMemoryRepository()
    {
        Root = Path.Combine(new InMemoryFileSystemOptions().CurrentDirectory, "repo");
        _fileSystem.CreateDirectory(Root);
    }

    public string Root { get; }

    public IFileSystem FileSystem => _fileSystem;

    public async Task<InMemoryRepository> WithFileAsync(string relativePath, string text)
    {
        var path = Path.Combine(Root, relativePath);
        _fileSystem.CreateDirectory(Path.GetDirectoryName(path) ?? Root);
        await _fileSystem.WriteAllTextAsync(path, text, TestContext.Current.CancellationToken);
        return this;
    }

    public SourceSet Sources(params string[] directories) => new()
    {
        FileSystem = _fileSystem,
        RepositoryRoot = Root,
        Directories = directories,
    };
}
