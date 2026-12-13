using Meadowlark.Foundation.Platform;
using Meadowlark.Foundation.Platform.Testing;

namespace Meadowlark.Foundation.Architecture.Tests;

public sealed class InMemoryRepository
{
    private readonly InMemoryFileSystem _fileSystem = new(TimeProvider.System);

    public InMemoryRepository()
    {
        Root = Path.Combine(new InMemoryFileSystemOptions().CurrentDirectory, "repo");
        _fileSystem.Directories.Create(Root);
    }

    public string Root { get; }

    public IFileSystem FileSystem => _fileSystem;

    public async Task<InMemoryRepository> WithFileAsync(string relativePath, string text)
    {
        var path = Path.Combine(Root, relativePath);
        _fileSystem.Directories.Create(Path.GetDirectoryName(path) ?? Root);
        await _fileSystem.Files.WriteTextAsync(path, text, TestContext.Current.CancellationToken);
        return this;
    }
}
