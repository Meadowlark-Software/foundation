namespace Meadowlark.Foundation.Platform.Tests;

// Abstract so that each implementation runs the same tests through a sealed subclass.
public abstract class DirectoryContract<TSubject> : IDisposable
    where TSubject : IFileSystemSubject, new()
{
    private const string Original = "original";

    private readonly TSubject _subject = new();

    private IFileSystem FileSystem => _subject.FileSystem;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AFileIsNotADirectoryAndADirectoryIsNotAFile()
    {
        var file = InRoot("note.txt");
        var directory = InRoot("folder");
        await FileSystem.Files.WriteTextAsync(file, Original, Token);
        FileSystem.Directories.Create(directory);

        Assert.True(FileSystem.Files.Exists(file));
        Assert.False(FileSystem.Directories.Exists(file));
        Assert.True(FileSystem.Directories.Exists(directory));
        Assert.False(FileSystem.Files.Exists(directory));
    }

    [Fact]
    public void CreatingADirectoryCreatesItsMissingParents()
    {
        var nested = InRoot("a", "b", "c");

        FileSystem.Directories.Create(nested);

        Assert.True(FileSystem.Directories.Exists(InRoot("a", "b")));
        Assert.True(FileSystem.Directories.Exists(nested));
    }

    [Fact]
    public void CreatingAnExistingDirectoryDoesNothing()
    {
        var directory = InRoot("folder");
        FileSystem.Directories.Create(directory);

        FileSystem.Directories.Create(directory);

        Assert.True(FileSystem.Directories.Exists(directory));
    }

    [Fact]
    public async Task CreatingADirectoryUnderAFileThrowsIoException()
    {
        var file = InRoot("note.txt");
        await FileSystem.Files.WriteTextAsync(file, Original, Token);

        Assert.ThrowsAny<IOException>(() => FileSystem.Directories.Create(Path.Combine(file, "child")));
    }

    [Fact]
    public void DeletingAMissingFileInAnExistingDirectoryDoesNothing()
    {
        FileSystem.Files.Delete(InRoot("missing.txt"));

        Assert.False(FileSystem.Files.Exists(InRoot("missing.txt")));
    }

    [Fact]
    public void DeletingAFileInAMissingDirectoryDoesNothing()
    {
        FileSystem.Files.Delete(InRoot("missing", "note.txt"));

        Assert.False(FileSystem.Directories.Exists(InRoot("missing")));
    }

    [Fact]
    public void DeletingADirectoryAsAFileThrowsUnauthorizedAccessAndKeepsIt()
    {
        var directory = InRoot("folder");
        FileSystem.Directories.Create(directory);

        Assert.Throws<UnauthorizedAccessException>(() => FileSystem.Files.Delete(directory));
        Assert.True(FileSystem.Directories.Exists(directory));
    }

    [Fact]
    public async Task DeletingANonEmptyDirectoryWithoutRecursionThrowsIoException()
    {
        var directory = InRoot("folder");
        FileSystem.Directories.Create(directory);
        await FileSystem.Files.WriteTextAsync(Path.Combine(directory, "note.txt"), Original, Token);

        Assert.ThrowsAny<IOException>(() => FileSystem.Directories.Delete(directory, recursive: false));
        Assert.True(FileSystem.Directories.Exists(directory));
    }

    [Fact]
    public async Task DeletingADirectoryRecursivelyRemovesEverythingInIt()
    {
        var directory = InRoot("folder");
        FileSystem.Directories.Create(Path.Combine(directory, "nested"));
        await FileSystem.Files.WriteTextAsync(Path.Combine(directory, "nested", "note.txt"), Original, Token);

        FileSystem.Directories.Delete(directory, recursive: true);

        Assert.False(FileSystem.Directories.Exists(directory));
        Assert.False(FileSystem.Files.Exists(Path.Combine(directory, "nested", "note.txt")));
    }

    [Fact]
    public void DeletingAMissingDirectoryThrowsDirectoryNotFound()
    {
        Assert.Throws<DirectoryNotFoundException>(() => FileSystem.Directories.Delete(InRoot("missing"), recursive: true));
    }

    [Fact]
    public async Task FilesAreListedSortedAsFullPathsMatchingThePattern()
    {
        foreach (var name in new[] { "b.txt", "a.txt", "c.md" })
        {
            await FileSystem.Files.WriteTextAsync(InRoot(name), Original, Token);
        }

        FileSystem.Directories.Create(InRoot("d.txt.folder"));

        Assert.Equal([InRoot("a.txt"), InRoot("b.txt")], FileSystem.Directories.EnumerateFiles(_subject.Root, "*.txt"));
    }

    [Fact]
    public async Task ARecursiveListingIncludesNestedFiles()
    {
        FileSystem.Directories.Create(InRoot("nested"));
        await FileSystem.Files.WriteTextAsync(InRoot("top.txt"), Original, Token);
        await FileSystem.Files.WriteTextAsync(InRoot("nested", "deep.txt"), Original, Token);

        Assert.Equal([InRoot("top.txt")], FileSystem.Directories.EnumerateFiles(_subject.Root, "*"));
        Assert.Equal(
            [InRoot("nested", "deep.txt"), InRoot("top.txt")],
            FileSystem.Directories.EnumerateFilesRecursively(_subject.Root, "*"));
    }

    [Fact]
    public void DirectoriesAreListedSortedWithoutFilesOrNestedDirectories()
    {
        FileSystem.Directories.Create(InRoot("beta", "inner"));
        FileSystem.Directories.Create(InRoot("alpha"));
        FileSystem.Files.WriteText(InRoot("note.txt"), Original);

        Assert.Equal([InRoot("alpha"), InRoot("beta")], FileSystem.Directories.EnumerateDirectories(_subject.Root));
    }

    // Physical listings once omitted hidden entries that in-memory ones included, so tests passed on files never listed
    // on disk.
    [Fact]
    public void HiddenEntriesAreListed()
    {
        FileSystem.Directories.Create(InRoot(".config"));
        FileSystem.Files.WriteText(InRoot(".config", "tools.json"), Original);
        FileSystem.Files.WriteText(InRoot(".gitignore"), Original);

        Assert.Equal([InRoot(".gitignore")], FileSystem.Directories.EnumerateFiles(_subject.Root, "*"));
        Assert.Equal(
            [InRoot(".config", "tools.json"), InRoot(".gitignore")],
            FileSystem.Directories.EnumerateFilesRecursively(_subject.Root, "*"));
        Assert.Equal([InRoot(".config")], FileSystem.Directories.EnumerateDirectories(_subject.Root));
    }

    [Fact]
    public void ListingAMissingDirectoryThrowsDirectoryNotFound()
    {
        var missing = InRoot("missing");

        Assert.Throws<DirectoryNotFoundException>(() => FileSystem.Directories.EnumerateFiles(missing, "*"));
        Assert.Throws<DirectoryNotFoundException>(() => FileSystem.Directories.EnumerateFilesRecursively(missing, "*"));
        Assert.Throws<DirectoryNotFoundException>(() => FileSystem.Directories.EnumerateDirectories(missing));
    }

    [Fact]
    public void TheParentOfAPathIsTheDirectoryHoldingIt()
    {
        Assert.Equal(_subject.Root, FileSystem.Directories.GetParent(InRoot("folder")));
        Assert.Equal(InRoot("folder"), FileSystem.Directories.GetParent(InRoot("folder") + Path.DirectorySeparatorChar));
        Assert.Null(FileSystem.Directories.GetParent(Path.GetPathRoot(_subject.Root) ?? string.Empty));
    }

    public void Dispose()
    {
        _subject.Dispose();
        GC.SuppressFinalize(this);
    }

    private string InRoot(params string[] parts) => Path.Combine([_subject.Root, .. parts]);
}

public sealed class PhysicalDirectoryTests : DirectoryContract<PhysicalSubject>;

public sealed class InMemoryDirectoryTests : DirectoryContract<InMemorySubject>;
